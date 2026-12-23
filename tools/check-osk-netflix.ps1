<#
.SYNOPSIS
    Tickets 8.4, 8.5, 8.6, 8.8, 8.9, 8.23 and 8.25 check (AD-1, AD-8, AD-9, AD-14; DW-11, DW-22, DW-220, DW-222, DW-286, DW-287): the on-screen keyboard window of the product over the search
    field of Netflix, measured on the real window: M1 the panel is the window under the pointer at 5 points, M2 it never takes the foreground or the page's
    focus, M3 letters of the D-pad reach the field in 3 s, M4 the cursor (step 4, ticket 8.6): the clip is the rectangle of the window drawn in by the corner
    inset (ticket 8.22), a cursor pushed out of it stops on its edge in the per-monitor DPI space, a move over a key moves the focus, a click types the key or deletes with "Usun", a click really
    outside the window (the clip lifted by the check) is swallowed, and none of it activates the window; step 4b a word with a digit, a space and a Polish
    letter through the "123" layer, "Usun", "Spacja" and long OK, M6 Home at least 3 times closes it and OK on the field opens it again. Live, on this
    machine, on a copy of the Netflix profile.
    -Target foreground (tickets 10.9, 10.10) types over a `native` tile instead: Notepad by default, the UI of the Moonlight client with -ForegroundApp moonlight.

.DESCRIPTION
    Windows PowerShell, no elevation. Same set-up as tools/check-netflix-dpad.ps1: the published app is copied to %TEMP% and runs a throwaway web tile
    `netflix-osk-check` (service netflix, Edge, cdpPort 9236) with its own profile `profiles\netflix-osk-check`, a robocopy of `profiles\netflix` without
    caches; the real `apps.json` is put back in `finally`; the harness stays off; while `foreground.lock` of the pause measurement names a live process the
    script waits. It imports tools/MediaStation.Checks.psm1 and borrows the probe's CDP helpers and page expressions of tools/check-netflix-dpad/ (the
    check never sends the keyboard's `Input.insertText` itself: every letter comes from the product's OSK, through the D-pad).

    The keys of the remote are injected with `keybd_event` (the codes of the user's `input.json`), the pointer is `SetCursorPos` and `mouse_event`
    (`SendInput` family). The check calls `SetForegroundWindow` only to put the app on top at the start, as the other checks do; during the measurements
    the product's own WindowManager restores the app after Home. The typed marker is never printed or written to the evidence: the page compares it, and the
    end of the run looks for it in the app log and in the evidence.

      1. start: the keyboard window exists from the start (`oskWindowCreated`), is hidden, has the extended style of AD-9; gate and /browse.
      1b. the keyboard button over a page without a field (ticket 8.25, AD-8 "Klawiatura bez pola", AD-9 "Wskazowka bez pola", DW-286): on /browse, no field with the
         focus, F2 opens the keyboard (`oskOpened` with `appId`, reason `keyboard`, `field` false, no `oskIgnored`), the window is shown, 86 stage pixels higher than
         the show over the field of step 2 (+- 2 physical pixels after the scale, the hint line in its place, screenshot `osk-hint.png`); the D-pad types the marker,
         "Usun" and "Spacja" (the panel answers: `oskActionApplied` grows), and nothing reaches the page: no `textInsertDropped`, no `oskTextDropped`, no keydown, the
         address stays; F2 again closes it (`oskClosed` reason `keyboard`, action `keyboard`). A keydown the page does see is the problem `bare: the page saw
         keydown x<n> <breakdown> <origins>` with a `page-keys` record (ticket 11.17, DW-302, Get-PageKeysProblem of tools/check-netflix-dpad/helpers.ps1: the keys, the
         step and the foreground owner of each, and its class `product`, `device` or `text`; the same text and record in step 3 as `type`), so the next unstable one shows its source.
         Ticket 13.13 (AD-8 "Zamkniecie OSK bez pola", DW-299): before F2 the ring stands on a card of a row (the D-pad puts it there); after the close it stands on the same
         card: the same `href`, the same row index and a rectangle within 2 px, one ring (record `bare-ring-kept`, Get-BareRingProblems; the `href` is compared on the page,
         only booleans and a distance leave it). With the keyboard open there is no ring.
      2. open: up to the header, right to the search icon, OK. `oskOpened` (textFocus), the window is shown by the WindowManager (`oskWindowShown`, timings in
         the evidence). M1, M2 (foreground and `document.hasFocus()` and the field's focus unchanged, `input-active` and no ring), screenshot `osk-open.png`.
         Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono", DW-287): the cursor stood at the corner of the browser window, outside the keyboard window, and it
         does not move at the open (`cursor-open`: `drift` 0), nor is it clipped (`GetClipCursor` is not the keyboard window).
      3. M3: a marker of 4 letters with the D-pad (arrows and OK): after each OK `/search?q=` holds the letters so far within 3 s, no key of the page.
      4. M4 and the cursor (ticket 8.6): 4.0 (ticket 8.23) the cursor on the left edge of the window rectangle at mid height, in the strip the inset leaves out,
         does not engage the clip and is not moved (`cursor-band`; ticket 11.17, DW-298: `cursor-band-position` says the cursor really stood in that strip,
         Test-InInsetBand), and an injected move to the middle engages it, again without a move (`cursor-engage`);
         `GetProcessDpiAwareness` of the product (expected per-monitor, 2: PerMonitorV2 through the manifest, AD-8; evidence for DW-11); `GetClipCursor` is the rectangle of the window drawn in
         by one inset on all four sides, `1 <= inset <= ceil(22 x panel width / 1696)` (the radius in px; ticket 8.22, DW-288), and the four corner pixels of the clip
         have the keyboard window under them (`WindowFromPoint`; record `cursor-clip`: `inset`, `cornersOnKeyboard`);
         injected relative moves in four directions leave the cursor on the edge of the clip (`GetCursorPos` in the per-monitor context, within 1 px of
         the edge); the absolute move to the center (within 3 px) and each push to an edge (within 1 px) read the cursor twice 80 ms apart with the check
         idle and repeat up to 3 times (ticket 8.19, DW-267): a fixed offset at rest keeps the old problem ("the injected coordinates and GetCursorPos
         disagree"; ticket 11.17, DW-271: two attempts at rest whose offsets differ by more than the threshold are not a steady offset), no landing and fewer than two
         agreeing attempts at rest is the problem "another input source moved the cursor" (a remote or a mouse in a hand), a push
         that leaves the window is `outside` (its own problem, no retry), and each attempt is
         in `measurements.jsonl` (`cursor-center`, `cursor-edge-*`: `attempts`, `verdict`); an absolute move over `p` moves the focus (`oskPointerApplied`, no typing), a press alone types nothing and the release types `p`, a click
         on "Usun" deletes it; with the clip lifted by the check, a click above the panel is swallowed by the click gate, the window rectangle, whether or not the clip
         is on (the field keeps its focus, `cursor-click-outside`), the clip does not come back while the cursor stands outside and engages again when it returns
         into the window (`clip-reengage`).
         4.6 (tickets 8.18, 8.22): the cursor pushed into each of the four corners of the clip (the corner pixel of the narrowed rectangle, which lies in the
         rounded window region: `onKeyboard`, and the page sees no `mousemove` from the first push to the last corner: `pageMoves 0`) and a click there
         (the click rule of 8.18 stays the net for a cursor that gets out of the clip anyway): the keyboard stays open, the field keeps its focus and its text, the page sees no pointerdown, mousedown or click
         and no `pageTextFocusHandled` that ends the field arrives, the keyboard applies nothing for it (no `oskPointerApplied` that types, deletes or
         closes) and it is still open 1 s after the last corner (`cursor-corner-*` records). The decision per corner is Get-CornerClickProblems (ticket 11.17,
         DW-275), with a red fixture of its own: a click that the page counted.
         The foreground, the field, the address and the `oskWindowActivated` count stay. Moving the foreground to a foreign window is step 6c (ticket 8.8: the
         page no longer reports the loss of the window's activation as `textFocus false`); the clip is released over the foreign window and comes back with
         the app (DW-243; also a unit test, ClipCursorGateTests); "on the window" means the window rectangle drawn in by one equal inset up to the radius
         (ticket 8.22, Test-ClipInsetOfWindow of the module), as the clip of the app is: 0..radius while a foreign window is on top, 1..radius when it comes back.
      4.7 the button held (ticket 8.16, AD-8 "Przytrzymanie w osk"; DW-241, DW-242, DW-264): held over `a` for longer than `timing.longPressMs` of input.json it
         opens the row of variants with the focus on the first one (one `oskPointerApplied` with `event` `hold`, `focusChanged` true, `typed` false; screenshot
         `osk-cursor-long-click`), the field is unchanged and the release is no click (`cursor-long-click`); held over "Gotowe" the keyboard stays open
         (`cursor-hold-done`); with 4 characters typed after the marker, held over "Usun" for `longPressMs` + 2.5 x `timing.repeatIntervalMs` it deletes one
         character on the threshold and one every interval, so the field loses at least 2 characters, as many as the `deleted` entries, it is a prefix of what
         was typed and nothing more is lost 1 s after the release (`cursor-hold-delete`); the field is then restored to the marker.
         Ticket 11.17 (DW-280): 4.7e the button held on "Usun" and, while it is held, the clip lifted and the cursor taken just above the window: the series stops (at most
         one more deletion, none after the release outside the window, every character lost is a logged deletion, the page sees no click: `cursor-series-exit`) and
         the clip engages again when the cursor comes back (`cursor-series-exit-reengage`). Ticket 13.14 (DW-339): the port reads the cursor at each term of the hold, so the series
         ends at the exit and does not run on after the release outside the window; a series that does is a problem of the run, as every other step. The padding is 16 characters, so the series should not reach the marker (a problem if it does); 4.7f the button held on "Usun" for `(repeatIntervalMs + longPressMs) / 2` ms
         is a click, exactly one deletion and no `hold` entry (`cursor-hold-short`); 4.7d OK held for `longPressMs` + 300 ms on "Gotowe" (reached from the first letter:
         down x3 and right x2) does not close the keyboard (`ok-hold-done`), as the mouse in 4.7b; 4.7d comes after the M4 checks, because its keys are keyboard Actions.
      4b. the word (ticket 8.5): from the first letter `1` through "123" (the symbols layer, back with "abc"), a `z` that "Usun" deletes, "Spacja" and the
         variant of `a` with a long OK; `/search?q=` is compared on the page after each part (the text is never printed, logged or put in the evidence),
         the long OK types nothing until OK picks the variant, and the Polish letter is nowhere in the app log.
      4c. OK held on "Usun" (ticket 8.16; the `long` of OK in `osk` starts the repeats of the held key): with at least 4 characters after the marker, OK held for
         `longPressMs` + 2.5 x `repeatIntervalMs` deletes at least 2 characters, as many as the `oskActionApplied` entries that deleted, the text left is a prefix
         of what was typed and nothing more is lost 1 s after the key-up (`ok-hold-delete`); the Polish letter of step 4b is not affected.
      3-4c also count the `pageTextFocusHandled` entries that end a field (ticket 8.8, DW-227: with the keyboard open each one closes it): none may arrive while
         the keyboard types or deletes, or the run is blocked with that measurement.
      5. Back closes it (`oskClosed back` with `action back`, `osk{false}` delivered, window hidden, field blurred; ticket 8.21: and no `ShowShell` or
         foreground>background of the app within 1.5 s of it, here and after every other Back of the check; ticket 11.17: within Get-ShellAfterBackBudgetMs of the
         module, 1.5 s with the default `foregroundSettleMs` of 300 ms and longer with a larger one (DW-293), and no `foregroundChanged owner=shell` either, DW-291).
         Ticket 8.23: the cursor stays where it was (`cursor-still-back`).
      5b. (ticket 8.25, ticket 13.13) a field that shows up after the keyboard opened without one: on the results after step 5, F2 opens the keyboard (`field` false)
         and the PAGE gives the search field the focus (DW-299, `onOskOpened` of the Netflix driver; the check does not focus it): `oskFieldGained` names the same show within 3 s
         and `oskClosed` does not come between, the field is `document.activeElement` with the caret at the end (record `search-field-given`: booleans and the length only,
         Get-SearchFieldGivenProblems), the window keeps its height (+- 2 physical px; ticket 11.15, DW-300: the strip of the hint stays reserved, so the cursor clip,
         a rectangle inside the window, does not shrink under the cursor; stage `late-field-window`, field `unchanged`), a letter of the panel reaches `?q=`, Back closes it
         like a keyboard with a field, with the ring on the first result and the field blurred.
      6 (round 1, ticket 8.25) Over the home screen, after the first Home: F2, F2, F2 and Home: `oskOpened` without `appId` (`field` false) with `snapshotPublished` `shellOsk` true,
         `oskClosed` reason `keyboard`, `shellOsk` false, a second `oskOpened`, then Home closes it (`oskClosed` reason `exit`, action `home`, `shellOsk` false); the
         shell stays on top and OK on the tile brings the same app back.
      6. M6: Home 3 times with the panel open: the shell on top, `oskClosed exit` with `action home` (ticket 8.21), `osk{false}` delivered, the window hidden; OK on the tile brings the page
         back with the foreground on Edge, and the way back to the field and OK opens it again. Ticket 8.23 (DW-289, ticket 8.24): after every Home the cursor stands
         where it stood at the open (`cursor-still-home-<i>`: `drift` 0).
      6b. a new document with the keyboard open (ticket 8.8, DW-112 part two): the same address is opened again, the host sends `osk{active:true}` to the new
         document (a second `pageOskDelivered {active: true}`), the keyboard stays open and the field is `input-active` (the check focuses the field when the late
         autofocus of Netflix did not); a `false`
         of the old document that got through would close it with `textFocusLost` (AD-8): a safe direction, but then the resend was not measured, so the step
         is not applicable for that run and the run goes on.
      6c. a foreign window on top with the keyboard open (ticket 8.8, AD-7 "Utrata aktywacji okna nie jest faktem", AD-15): the desktop window takes the
         foreground, the page's `focusout` of the field comes with the field still `document.activeElement`, so no `textFocus false` reaches the host and the
         keyboard stays open; the foreground goes back to Edge and the field is still `input-active`. When the system refuses to put the desktop on top
         (foreground lock), the step is not applicable and the run goes on with steps 7 and 8.
      6d. a field with the focus outside Foreground (ticket 8.9, DW-110, DW-254; AD-7 "Kierunek DW-110"), in three rounds, each with the focus recorder of the page
         (`focusin`, `focusout`, `focus`, `blur` of the window and `document.hasFocus()`, no field value) over Home and the way back: Home over the open keyboard
         (the keyboard closes, the late `false` forgets the field, the keyboard button then opens the keyboard without a field: `oskOpened` `field` false, no `oskIgnored`, ticket 8.25); Home with the keyboard closed, the field focused
         by CDP in Background, the way back by the tile; the same with the way back by a switch from outside (`SetForegroundWindow`). A fact `true` the page
         reports in Background is remembered: the return opens nothing by itself, and the keyboard button (F2) opens the keyboard (`oskOpened`, reason
         `keyboard`). When Chromium gives the page no fact in Background, the round is not applicable and the events are in the evidence. 6c records the same
         events over a foreign window.
      7. results: /search?q=<letter>, the panel opens by OK on the field; "Gotowe" closes it with the ring on the first result and the field blurred; again,
         Back closes it the same way. The cursor, too (ticket 8.23, AD-8 "Kursor stoi tam, gdzie go zostawiono", R14, which replaces the park of ticket 8.15): the
         product never moves it. Each round opens at the control point (a strip of the header without cards, outside the keyboard window): drift 0 and no clip
         (`cursor-still-open-<name>`). For "Gotowe" the cursor then goes onto the key (the pointer sets the focus, OK presses it), for Back over a result card under the
         keyboard window, at least 60 px from the edges of the window; in the round of Back, before that, the cursor is pushed into each of the four corners of the clip
         for 3 s (ticket 8.22, DW-288): the page sees no `mousemove`, the keyboard window is under the cursor and no preview opens (`results-corner-<name>`:
         `onKeyboard`, `pageMoves`, `previewOpen`, `cardUnderCorner` = a card lies under the corner pixel of the window rectangle; when under no corner there is one,
         `previewBranchLive false` says the preview branch was not live and the move counter decides). 3 s after the close it stands at the same point
         (`cursor-after-<name>`: `drift` 0), hidden (`cursorHandleZero`), the page holds the hover off (`pointerSheetOn`), the card under it, if any, has no `:hover`
         (`cardHovered` false) and no preview is open (`previewOpen` false), in none of the samples taken every 100 ms from the close on (ticket 11.17, DW-276:
         `cursor-after-<name>-sample`, Get-AfterCloseSampleProblems; a point outside the view of the page is "not measured", never a pass); `inKeyboard` and `inCard` are only recorded. The second sheet of the page
         (`pointer-events: none` on everything but the root) makes `elementFromPoint` land on `html`, so the page facts of this check are read with the sheets that
         hold `pointer-events` switched off for the one synchronous expression (Get-CssPointFacts). The keyboard then opens again by the keys only. Round "done": the
         cursor goes to the control point for 3.5 s, the keyboard opens there without a move (`cursor-still-reopen-done`) and the first click, without a move, is
         outside the window: it is swallowed by the click gate (ticket 8.20, AD-8, R5, R6: `reopen-click-done`: `pageClicks 0`, `focusLost 0`, `closed 0`, `open true`,
         no `oskPointerApplied` that types, deletes or closes). Round "back": the cursor stays over the card, the keyboard opens without a move, the clip engages
         after one arrow key and for 3 s no preview opens and the card has no hover (`reopen-open-back`), then Back leaves the cursor in place. When the cursor stands
         outside the reopened window (the window follows the shell monitor since ticket 11.16) the clip is not asked about: the sub-step is not applicable, with its reason
         (exit code 2; ticket 11.17, DW-298, Get-ReopenClipVerdict). Once, with the
         keyboard closed, two trusted relative moves on the card (+4, -4 px) wake the page and then a 4 px move every 700 ms (a move below 2 CSS px at a device ratio of 2 reaches the page as no `mousemove`, and the page recomputes `:hover` only on a real move) for at most 4 s must open the preview
         (`preview-control`: `wakeSeen`, `hoverSeen`, `previewSeen`), or the detector is blind; the hover and the preview are latched over all the samples of the loop,
         because the modal of the preview covers the card and the last sample alone has no hover (ticket 11.17, DW-276, Get-PreviewControlProblems); `wakeSeen false`
         means the sheet swallows the trusted mouse, and the run is `blocked` for the ticket (it does not soften the rule). Where the cursor is on the page comes from a calibration with the page's `mousemove` at the
         control point, since the check does not know the CSS origin.
      8. end: no `oskWindowActivated` in the run, `oskFont` is Roboto Flex (`loaded` and, ticket 8.25, `loadedBody`), the marker is nowhere in the app log or the evidence, and the typed text cannot be
         replayed from the app log (ticket 8.13, retro F25; Get-OskShowLeaks of the module): inside every show (`oskOpened` to `oskClosed` of its showId) there
         is no `action` entry of a panel key (up, down, left, right, ok, back; Home and Keyboard stay), no `kind` or `phase` in `oskActionApplied`, no other entry
         with a panel `kind` or a raw key code (`vk`, `usage`), and no keyboard entry with a field outside its list. As diagnostic evidence only, the text that
         Get-OskReplayText (a port of the panel model of the app) replays from those panel keys does not hold the marker. Only the counts, the replay length and
         whether it holds the marker are written (`end-replay` in `measurements.jsonl`), never the text. Entries logged before `oskOpened` (the opening race,
         DW-259, DW-261) are outside the shows.

    Evidence (`measurements.jsonl`, screenshots) goes to `logs\osk-netflix-evidence-<ts>`; the screenshots show the field, so they stay outside the repo.

    -Target foreground -ForegroundApp moonlight (ticket 10.10, AD-9, DW-248, DW-250) runs the same keyboard over the UI of the real Moonlight client (no stream, no pairing,
    the host list unchanged) from a `native` tile: tools/check-osk-netflix/moonlight-ui.ps1, steps M1 to M7. The address of an unreachable host (192.0.2.10, RFC 5737)
    goes into the "Add computer" dialog (Ctrl+N) by the D-pad, then a Polish letter and "Usun"; the overlay is measured over the full-screen client window.
    The dialog is cancelled and the host list is compared before and after (a changed list is restored from a copy and fails the run). The address and the
    letter are never printed or written to the evidence, only lengths and booleans.

    -Target foreground (ticket 10.9, AD-9, DW-247, DW-250, DW-251, DW-221) is another scenario of the same script: the keyboard over a `native` tile whose exe is
    Notepad, on its own empty temporary file (tools/check-osk-netflix/foreground.ps1, dot-sourced before the web preflight, so no Edge, profile or Netflix account is
    touched). The check stops with exit 2 when Notepad already runs (its tabs are a person's) or `foreground.lock` is held.
      F1. OK on the tile: the window of the file is the foreground window.
      F2. The Keyboard key: `oskOpened` with `field` true and `oskPanelShown` `targetKind` foreground; the foreground stays.
      F3. The D-pad types a marker of 4 letters, a Polish variant (long OK) and "Usun": the document of Notepad (read with WM_GETTEXT) holds exactly the marker, one
          `foregroundTextSent` per call, no `textInsertDropped`.
      F3p. (ticket 10.10, DW-248) F2 closes the keyboard and opens it again (a fresh panel), the D-pad types the phrase of the fixture walk `fg-phrase-walk` (a
          space, "pamietniki", a space, "wampirow", with the Polish letters, small letters only): the document holds the marker and the phrase, `foregroundTextSent`
          grows by the number of characters (20), no `textInsertDropped`; the phrase is nowhere in the log or the evidence.
      F4. A foreign window of the check (a WinForms window with a text box that writes only the length of its text to a file) on top, a mouse click on a key of the
          panel (ticket 11.7, DW-250): the port refuses the character, so exactly one `oskTextDropped` `targetNotForeground` and one `oskClosed` `reason=targetLost`
          without an `action` field, the keyboard is closed, the foreign window holds 0 characters, no `foregroundTextSent`, the document is unchanged.
      F5. "Save as" of Notepad on top (another window of the same process, the same handle of the target), the keyboard opened over it, OK: the same as F4
          (`targetNotForeground` x1, `oskClosed` `targetLost` x1 without `action`, keyboard closed), the text fields of the dialog and the document unchanged.
      F6. Ctrl+S saves the file, Home and Zamknij of the AppMenu close Notepad through the product (no taskkill).
    Over the whole run the marker is in neither the app log nor the evidence, and there is no `oskWindowActivated` or `inputInjectionShutdownTimedOut`;
    `oskTextDropped` appears only as `targetNotForeground`, exactly as often as F4 and F5 measured (the `targetChanged` branch needs a handle that names another
    window and is covered by unit tests; a `foregroundMismatch` of the sink is a race after the port's check and stays tolerated). A step the system does not let the check take
    (foreground lock, no second window) is not applicable with its reason in the evidence and does not fail the run, but a run that ends before F6 is not a pass.
    Evidence goes to `logs\osk-foreground-evidence-<ts>`.

    Steps (AD-22): `$Steps` holds the 38 steps of the three scenarios. `-Target web`: setup, 1, 1b, 2, 3, 4, 4b, 4c, 5, 5b, 6, 6b, 6c, 6d, 7, cleanup, end.
    `-Target foreground`: F-setup, F1, F2, F3, F3v, F3p, F4, F5, F6, F-end. `-Target foreground -ForegroundApp moonlight`: M-setup, M1, M2a, M2, M3, M4, M5, M6, M7,
    M-cleanup, M-end. `setup` is the copy of the install and of the profile before step 1, `end` of the web scenario is step 8 of the list above, and `cleanup` is the
    `finally`. `F-setup` and `M-setup` are the preflight and the set-up of the scenario, `F-end` and `M-end` are its `end` step, and `M-cleanup` is the `finally`
    of the Moonlight scenario. The steps of a scenario that does not run are NOT-APPLICABLE (the exception is a missing file of check-netflix-dpad, below).
    The run prints one line `STEP <id> <result> [<reason>]` for each step (Write-OskSteps, Get-OskStepResults), before `Evidence:` and before the
    `VERDICT not applicable` line of a run that stops in its preflight. A step with a problem is FAIL (a problem that belongs to no step fails every step of the scenario).
    The step in which the run stopped takes the result and reason of `Get-StopReason` of the module for the text of the stop (ticket 6.3): COULD-NOT-RUN with the reason `limit`,
    `no-session`, `foreground-refused` (a "(foreground lock)" text) or `no-build`, NOT-APPLICABLE with `no-hardware:moonlight-client`, FAIL for a text of the product or a text with no row. The steps of the scenario that were not entered have the result that goes with the reason of that text, or are FAIL when it has none
    (`Write-UnfinishedSteps` of the module); a part that did not run is COULD-NOT-RUN with the reason `foreground-refused` when the system refused the foreground to a window the check opened (6c, F4, F5), else FAIL (ticket 6.23, AD-22). A run that a problem aborted leaves the steps after it FAIL. `setup`, `cleanup` and
    `end` of the web scenario, `F-setup`, `M-setup` and `M-cleanup` are PASS when the run started and has no problem of their own. Any other step is PASS.
    The reasons are `limit`, `no-session`, `lock`, `no-profile`, `busy`, `foreground-refused`, `no-build` and `no-hardware:moonlight-client`; a run that stops before it starts with no reason (a missing file) is FAIL.
    The gate of `-ForegroundApp` with `-Target web` stands after the `not-under-runner` refusal (see -Manual); it prints every step NOT-APPLICABLE `not-selected` before its `VERDICT` line, and a missing file of check-netflix-dpad
    prints every step FAIL before its `missing` line (DW-440, backlog-51). tools/coverage-map.json has an item for each step.

    Exit code: 0 = every step passed. 1 = FAIL: at least one problem. 2 = not applicable, with the reason (login, `limit`, the profile gate, a held
    `foreground.lock`, no page state, a missing build, or a step 6b/6c not measured while the rest ran without a problem); then the measurements of the
    Netflix field go to the epic's acceptance (DW-222).

.PARAMETER SelfTest
    Ticket 11.17: runs the test scripts of this check (tools/check-run-entries.ps1 and tools/check-dpad-title-steps.ps1) in child processes of the same host
    through tools/run-check-selftests.ps1 and exits 0 only when both do. It starts no app, no Edge and no Netflix and writes no `config\`. The pure decisions of
    the steps, taken out of them in this ticket, have a green and a red case in check-run-entries.ps1: the cursor landing of 4 (DW-271), the inset band and
    the reopened window of 4.0 and `reopen-open-back` (DW-298), the corner click of 4.6 (DW-275), the keyboard keys of 4.7d, 4.7e and 4.7f (DW-280), the
    samples after the close and the preview control of 7 (DW-276), and the shell after a Back (DW-291, DW-293); the key breakdown of a stray keydown in
    steps 1b and 3 (DW-302) has its cases in check-dpad-title-steps.ps1. The `osk-steps/` cases of check-run-entries.ps1 check the STEP lines (one for each
    declared step) on fake facts and the wiring in the AST, and its `entry/` cases check the STEP lines of its early exits (the first preflight check, the -ForegroundApp gate, the refusal and a missing borrowed file).

.PARAMETER StrictKnownRed
    Ticket 11.17: a finding that the product is known not to meet yet (a DW entry owns it) is a KNOWN RED line of the run, a `known-red` record and the `knownRed`
    list of the summary, and does not fail the run. Today there is none (the series on "Usun" that went on after the cursor left the window, step 4.7e, DW-339,
    is fixed by ticket 13.14); the mechanism stays for a later entry.
    With -StrictKnownRed each of them is a problem like any other, so the run goes red until the product is fixed.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(10, 120)][int]$HelloSeconds = 45,
    [ValidateRange(10, 300)][int]$CardsSeconds = 60,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [ValidateRange(3, 10)][int]$HomeRounds = 3,
    [string]$EvidenceDir = '',
    [ValidateSet('web', 'foreground')][string]$Target = 'web',
    [ValidateSet('notepad', 'moonlight')][string]$ForegroundApp = 'notepad',
    [switch]$SelfTest,
    [switch]$StrictKnownRed,
    [switch]$Manual
)

# Ticket 11.17: -SelfTest runs the test scripts of this check (the log entries and the pure decisions of its steps, the key breakdown) in child processes and
# exits with their result. It starts no app, no Edge and no Netflix, touches no `config\` and imports nothing here, so it stands before everything else.
if ($SelfTest) {
    $global:LASTEXITCODE = $null
    & (Join-Path $PSScriptRoot 'run-check-selftests.ps1') -Check 'check-osk-netflix' -Scripts @('check-run-entries.ps1', 'check-dpad-title-steps.ps1')
    # A runner that did not run (missing, or a throw before its exit) leaves no exit code, and `exit $null` would be 0.
    if ($null -eq $LASTEXITCODE) { Write-Host 'SELFTEST FAIL: check-osk-netflix: tools/run-check-selftests.ps1 did not run to its end'; exit 1 }
    exit $LASTEXITCODE
}

$ErrorActionPreference = 'Stop'

# Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP).
$env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps (AD-22): one STEP line each, from the facts of the run (Write-OskSteps, Get-OskStepResults). The three scenarios share this one list (-Target web,
# -Target foreground, and -Target foreground -ForegroundApp moonlight); the steps of the scenarios that do not run are NOT-APPLICABLE.
# tools/coverage-map.json has an item for each step here (tools/test-coverage-map.ps1).
$Steps = @('setup', '1', '1b', '2', '3', '4', '4b', '4c', '5', '5b', '6', '6b', '6c', '6d', '7', 'cleanup', 'end', 'F-setup', 'F1', 'F2', 'F3', 'F3v', 'F3p', 'F4', 'F5', 'F6', 'F-end', 'M-setup', 'M1', 'M2a', 'M2', 'M3', 'M4', 'M5', 'M6', 'M7', 'M-cleanup', 'M-end')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
$OskScenario = if ($Target -eq 'foreground') { if ($ForegroundApp -eq 'moonlight') { 'moonlight' } else { 'foreground' } } else { 'web' }
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

# Ticket 10.10: -ForegroundApp picks the window of the foreground scenario; the web scenario has no such choice, so nothing is started for it.
# AD-22 (DW-440, backlog-51): the call selects no scenario, so each step is not-selected. The gate stands after Test-UnderRunner (AD-21).
if ($ForegroundApp -ne 'notepad' -and $Target -ne 'foreground') {
    foreach ($step in $Steps) { Write-StepResult -Id $step -Result 'NOT-APPLICABLE' -Reason 'not-selected' -Ledger $stepLedger }
    Write-Host 'VERDICT not applicable: -ForegroundApp applies to -Target foreground only'
    exit 2
}

$AppId = 'netflix-osk-check'
$Service = 'netflix'
$Browser = 'edge'
$CdpPort = 9236
$GateClicks = 8
$GateClickSeconds = 8
$TileSelector = 'button[data-uia^="profile-selector+tile-"]'
$LastProfileKey = 'ms-netflix-last-profile'
$ProfileIdPattern = '(?<![A-Z0-9])[A-Z0-9]{26}(?![A-Z0-9])'
$RingGapMs = 1250
$ProbeLetter = 'a'
$IconUia = 'navigation+actions+search+icon'
$FieldUia = 'navigation+actions+search+input'
# The letters of M3, typed with the D-pad: z (down 2, OK), q (up 2, OK), z, q. Four letters of a made-up word, so the search is of no interest.
$Marker = 'zqzq'
$MarkerWalk = @(@('down', 'down', 'ok'), @('up', 'up', 'ok'), @('down', 'down', 'ok'), @('up', 'up', 'ok'))
# Longer than the 3 s of the ticket by nothing: the typed letter must show in the address within this.
$TypeSeconds = 3
# Ticket 8.5: the Polish letter is built from its code point so the script file holds no non-ASCII text; it must be in the field and nowhere in a log.
$PolishA = [string][char]0x0105
$repoRoot = Split-Path -Parent $PSScriptRoot
$ExcludedProfileDirs = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('OskCheck.Native' -as [type])) {
    Add-Type -Namespace OskCheck -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT point);
[DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
[StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
[DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
[StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT ptScreenPos; }
[DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO info);
[DllImport("user32.dll")] public static extern bool GetClipCursor(out RECT rect);
[DllImport("user32.dll")] public static extern bool ClipCursor(IntPtr rect);
[DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
[DllImport("shcore.dll")] public static extern int GetProcessDpiAwareness(IntPtr process, out int awareness);
'@
}

$native = [OskCheck.Native]
# Physical pixels: the rectangle of the panel and the points over it are in the same units as the pointer.
[void]$native::SetProcessDPIAware()
$GA_ROOT = 2
$GWL_EXSTYLE = -20
$WS_EX_NOACTIVATE = 0x08000000
$WS_EX_TOOLWINDOW = 0x80
$WS_EX_TOPMOST = 0x8
$MOUSEEVENTF_LEFTDOWN = 2
$MOUSEEVENTF_LEFTUP = 4

$problems = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $problems
# { id, at } per Enter-Step (`at` ms since the epoch UTC, the clock of the page's `Date.now()`): which step a stray key of the page came in (ticket 11.17, DW-302).
$stepStarts = New-Object System.Collections.Generic.List[object]
$script:currentStep = 'setup'
$script:notApplicable = ''
# Steps that could not be measured while the run went on (6b, 6c): the verdict is then 2, unless a problem makes it 1.
$stepsNotApplicable = New-Object System.Collections.Generic.List[string]
# For the STEP lines (AD-22): the step in which the run stopped (the catch of the run sets it, because `finally` changes `currentStep`), and the steps that added an
# entry to `$stepsNotApplicable` (the id of `Enter-Step`).
$script:stoppedIn = ''
$stepsPartNotApplicable = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
# Findings of the product that a DW entry owns (ticket 11.17): listed in the verdict by name, not hidden, and they do not fail the run unless -StrictKnownRed. None today (DW-339 is fixed, ticket 13.14).
$knownRed = New-Object System.Collections.Generic.List[string]
$script:app = $null
$app = $null
$runIds = New-Object System.Collections.Generic.List[int]
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$sourceProfile = Join-Path $profilesRoot 'netflix'
$profileDir = Join-Path $profilesRoot $AppId
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ($(if ($Target -eq 'foreground') { 'osk-foreground-evidence-' } else { 'osk-netflix-evidence-' }) + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$inputPath = Join-Path $configDir 'input.json'
$backupPath = $appsPath + '.restore-bak'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$focusSource = Join-Path $repoRoot 'web\page\runtime\focus.ts'
$textFocusSource = Join-Path $repoRoot 'web\page\runtime\text-focus.ts'
$installRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-osk-check-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))
$installApp = Join-Path $installRoot 'app'
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'

function Get-OskStepResults {
    # Pure (AD-22): the result of each step of -Steps for its STEP line, from the facts of the run: step -> { result, reason }.
    # -Scenario is web, foreground or moonlight: the steps of the other scenarios are NOT-APPLICABLE with the reason not-selected (the call did not choose them; ticket 6.22),
    # whatever else holds. -Problems are the texts
    # `[<id>] <text>` of the check; -Entered are the ids of `Enter-Step`; -StoppedIn is the id in which the run stopped; -NotApplicable is the text of that stop;
    # -PartNotApplicable are the ids of the steps that added an entry to the list of parts that did not run. A part that the system refused the foreground for (the text has
    # "(foreground lock)") also has the entry `<id>:foreground-refused` (ticket 6.22 `<id>:lock`; renamed in ticket 6.23, AD-22: the check opened or raised the window itself).
    # The id that the run keeps for a step (in a problem, in -Entered, -StoppedIn and -PartNotApplicable) is the step id, except for these: F-setup and M-setup keep `setup`,
    # F-end and M-end keep `end`, and M-cleanup keeps `cleanup`.
    # The steps setup, cleanup, end, F-setup, M-setup and M-cleanup run whenever the run starts; the others run only through `Enter-Step`.
    # For each step of the scenario, the first rule that fits:
    #   -CouldNotRun: no result;
    #   a problem of the step, or a problem that belongs to no step of the scenario (also one with no `[...]`): FAIL;
    #   the step in which the run stopped, with a -NotApplicable text: the result and reason of Get-StopReason of the module for that text (ticket 6.3, DW-452);
    #   a step of `Enter-Step` that was not entered: no result;
    #   a step with the entry `<id>:foreground-refused` in -PartNotApplicable: COULD-NOT-RUN with the reason foreground-refused (the system refused the foreground to a window
    #   the check opened or raised; the same pair as Get-StopReason gives a stop with "(foreground lock)");
    #   a step in -PartNotApplicable with no such entry: FAIL (ticket 6.23, AD-22: a page or machine state that the run did not get is a fact of the run, and no reason of the list fits);
    #   else PASS.
    # A step with no result is not in the table: Write-OskSteps prints it with Write-UnfinishedSteps of the module (the result that goes with the reason of the stop text, or -Reason
    # of -CouldNotRun; FAIL when there is no reason).
    param(
        [string[]]$Steps = @(),
        [string]$Scenario = 'web',
        [string[]]$Problems = @(),
        [string[]]$Entered = @(),
        [string]$StoppedIn = '',
        [string]$NotApplicable = '',
        [string[]]$PartNotApplicable = @(),
        [switch]$CouldNotRun,
        [string]$Reason = ''
    )
    $results = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    $internal = @{ 'F-setup' = 'setup'; 'F-end' = 'end'; 'M-setup' = 'setup'; 'M-cleanup' = 'cleanup'; 'M-end' = 'end' }
    $frame = @('setup', 'cleanup', 'end', 'F-setup', 'M-setup', 'M-cleanup')
    $mine = New-Object System.Collections.Generic.List[string]
    foreach ($step in $Steps) {
        $own = switch ($Scenario) { 'foreground' { $step -cmatch '^F' } 'moonlight' { $step -cmatch '^M' } default { $step -cnotmatch '^[FM]' } }
        if ($own) { $mine.Add($step) }
    }
    $ids = New-Object System.Collections.Generic.HashSet[string] ([System.StringComparer]::Ordinal)
    foreach ($step in $mine) { [void]$ids.Add($(if ($internal.ContainsKey($step)) { $internal[$step] } else { $step })) }
    $stop = if ($NotApplicable.Length -gt 0) { Get-StopReason -Text $NotApplicable } else { $null }
    $problemSteps = New-Object System.Collections.Generic.HashSet[string] ([System.StringComparer]::Ordinal)
    $orphan = $false
    foreach ($problem in $Problems) {
        $m = [regex]::Match([string]$problem, '^\[([^\]]*)\] ')
        if ($m.Success -and $ids.Contains($m.Groups[1].Value)) { [void]$problemSteps.Add($m.Groups[1].Value) } else { $orphan = $true }
    }
    foreach ($step in $Steps) {
        # A step of another scenario is NOT-APPLICABLE with the reason not-selected.
        $result = 'NOT-APPLICABLE'; $why = 'not-selected'
        if ($mine.Contains($step)) {
            $why = ''
            $id = if ($internal.ContainsKey($step)) { $internal[$step] } else { $step }
            if ($CouldNotRun) { continue }
            elseif ($orphan -or $problemSteps.Contains($id)) { $result = 'FAIL' }
            elseif ($StoppedIn -ceq $id -and $null -ne $stop) { $result = $stop.Result; $why = $stop.Reason }
            elseif ($frame -cnotcontains $step -and @($Entered) -cnotcontains $id) { continue }
            elseif (@($PartNotApplicable) -ccontains $id) {
                if (@($PartNotApplicable) -ccontains ($id + ':foreground-refused')) { $result = 'COULD-NOT-RUN'; $why = 'foreground-refused' }
                else { $result = 'FAIL'; $why = '' }
            }
            else { $result = 'PASS'; $why = '' }
        }
        $results[$step] = [pscustomobject]@{ result = $result; reason = $why }
    }
    return , $results
}

function Write-OskSteps {
    # AD-22: one STEP line for each step of $Steps, in its order, from the facts of the run (Get-OskStepResults); it prints nothing else.
    # -Facts are the named parameters of Get-OskStepResults after -Steps. A step with no result in the table is printed by Write-UnfinishedSteps of the module
    # (ticket 6.3): COULD-NOT-RUN with the reason of the stop text (with -CouldNotRun, of Facts.Reason), FAIL when there is none.
    param([hashtable]$Facts, [System.Collections.Generic.HashSet[string]]$Ledger = $null)
    if ($null -eq $Ledger) { $Ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal) }
    $r = Get-OskStepResults -Steps $Steps @Facts
    $unfinishedReason = if ($Facts.ContainsKey('CouldNotRun') -and $Facts['CouldNotRun']) { [string]$Facts['Reason'] } else { (Get-StopReason -Text ([string]$Facts['NotApplicable'])).Reason }
    if ($r.ContainsKey('setup')) { Write-StepResult -Id 'setup' -Result $r['setup'].result -Reason $r['setup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('setup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('1')) { Write-StepResult -Id '1' -Result $r['1'].result -Reason $r['1'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('1b')) { Write-StepResult -Id '1b' -Result $r['1b'].result -Reason $r['1b'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('1b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('2')) { Write-StepResult -Id '2' -Result $r['2'].result -Reason $r['2'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('3')) { Write-StepResult -Id '3' -Result $r['3'].result -Reason $r['3'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('4')) { Write-StepResult -Id '4' -Result $r['4'].result -Reason $r['4'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('4b')) { Write-StepResult -Id '4b' -Result $r['4b'].result -Reason $r['4b'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('4c')) { Write-StepResult -Id '4c' -Result $r['4c'].result -Reason $r['4c'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('4c') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('5')) { Write-StepResult -Id '5' -Result $r['5'].result -Reason $r['5'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('5b')) { Write-StepResult -Id '5b' -Result $r['5b'].result -Reason $r['5b'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('5b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('6')) { Write-StepResult -Id '6' -Result $r['6'].result -Reason $r['6'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('6b')) { Write-StepResult -Id '6b' -Result $r['6b'].result -Reason $r['6b'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6b') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('6c')) { Write-StepResult -Id '6c' -Result $r['6c'].result -Reason $r['6c'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6c') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('6d')) { Write-StepResult -Id '6d' -Result $r['6d'].result -Reason $r['6d'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('6d') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('7')) { Write-StepResult -Id '7' -Result $r['7'].result -Reason $r['7'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('7') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('cleanup')) { Write-StepResult -Id 'cleanup' -Result $r['cleanup'].result -Reason $r['cleanup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('cleanup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('end')) { Write-StepResult -Id 'end' -Result $r['end'].result -Reason $r['end'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('end') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F-setup')) { Write-StepResult -Id 'F-setup' -Result $r['F-setup'].result -Reason $r['F-setup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F-setup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F1')) { Write-StepResult -Id 'F1' -Result $r['F1'].result -Reason $r['F1'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F2')) { Write-StepResult -Id 'F2' -Result $r['F2'].result -Reason $r['F2'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F3')) { Write-StepResult -Id 'F3' -Result $r['F3'].result -Reason $r['F3'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F3v')) { Write-StepResult -Id 'F3v' -Result $r['F3v'].result -Reason $r['F3v'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F3v') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F3p')) { Write-StepResult -Id 'F3p' -Result $r['F3p'].result -Reason $r['F3p'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F3p') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F4')) { Write-StepResult -Id 'F4' -Result $r['F4'].result -Reason $r['F4'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F5')) { Write-StepResult -Id 'F5' -Result $r['F5'].result -Reason $r['F5'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F6')) { Write-StepResult -Id 'F6' -Result $r['F6'].result -Reason $r['F6'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('F-end')) { Write-StepResult -Id 'F-end' -Result $r['F-end'].result -Reason $r['F-end'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('F-end') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M-setup')) { Write-StepResult -Id 'M-setup' -Result $r['M-setup'].result -Reason $r['M-setup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M-setup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M1')) { Write-StepResult -Id 'M1' -Result $r['M1'].result -Reason $r['M1'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M1') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M2a')) { Write-StepResult -Id 'M2a' -Result $r['M2a'].result -Reason $r['M2a'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M2a') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M2')) { Write-StepResult -Id 'M2' -Result $r['M2'].result -Reason $r['M2'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M2') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M3')) { Write-StepResult -Id 'M3' -Result $r['M3'].result -Reason $r['M3'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M3') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M4')) { Write-StepResult -Id 'M4' -Result $r['M4'].result -Reason $r['M4'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M4') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M5')) { Write-StepResult -Id 'M5' -Result $r['M5'].result -Reason $r['M5'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M5') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M6')) { Write-StepResult -Id 'M6' -Result $r['M6'].result -Reason $r['M6'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M6') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M7')) { Write-StepResult -Id 'M7' -Result $r['M7'].result -Reason $r['M7'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M7') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M-cleanup')) { Write-StepResult -Id 'M-cleanup' -Result $r['M-cleanup'].result -Reason $r['M-cleanup'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M-cleanup') -Ledger $Ledger -Reason $unfinishedReason }
    if ($r.ContainsKey('M-end')) { Write-StepResult -Id 'M-end' -Result $r['M-end'].result -Reason $r['M-end'].reason -Ledger $Ledger } else { Write-UnfinishedSteps -Steps @('M-end') -Ledger $Ledger -Reason $unfinishedReason }
}

function Stop-CouldNotRun {
    # Before the run starts anything: -StepReason ('lock', 'no-profile', 'busy', 'no-build' or 'no-hardware:moonlight-client', else none) is the reason of the STEP lines (AD-22), which come before the VERDICT line.
    param([string]$Reason, [string]$StepReason = '')
    Write-OskSteps -Facts @{ Scenario = $OskScenario; CouldNotRun = $true; Reason = $StepReason } -Ledger $stepLedger
    Write-Host "VERDICT not applicable: $Reason"
    exit 2
}

function Stop-NotApplicable {
    # Inside the run: `finally` still has to clean up, so this leaves through the catch.
    param([string]$Reason)
    $script:notApplicable = $Reason
    throw "not applicable: $Reason"
}

function Problem {
    param([string]$Message)
    $problems.Add(('[{0}] {1}' -f $script:currentStep, $Message))
    Note "  PROBLEM: $Message"
}

function Add-KnownRed {
    # A finding the product is known not to meet: the step and the DW entry are in the text, the run prints it as KNOWN RED and records it. With -StrictKnownRed it is a problem.
    param([string]$Dw, [string]$Message)
    if ($StrictKnownRed) { Problem "$Message ($Dw, -StrictKnownRed)"; return }
    $text = ('[{0}] {1} ({2})' -f $script:currentStep, $Message, $Dw)
    $knownRed.Add($text)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'known-red'; step = $script:currentStep; dw = $Dw; message = $Message })
    Note "  KNOWN RED ($Dw, the product): $Message"
}

function Enter-Step {
    param([string]$Id, [string]$Title)
    $script:currentStep = $Id
    Start-StepPart -Id $Id
    $stepStarts.Add([pscustomobject]@{ id = $Id; at = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() })
    Note "=== $Id. $Title ==="
}

Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) Problem $Message } -Foreground { Get-Foreground } -ProfileProcesses { Get-ProfileProcesses }

# -Target foreground (ticket 10.9): the keyboard over a `native` tile with Notepad, before any web preflight, so no Edge, profile or Netflix account is touched.
if ($Target -eq 'foreground') {
    . (Join-Path $PSScriptRoot 'check-osk-netflix\foreground.ps1')
    if ($ForegroundApp -eq 'moonlight') {
        . (Join-Path $PSScriptRoot 'check-osk-netflix\moonlight-ui.ps1')
        exit (Invoke-MoonlightUiScenario)
    }
    exit (Invoke-ForegroundScenario)
}

# The probe's helpers and page expressions, dot-sourced into this scope (they use the variables above).
foreach ($borrowed in @('helpers.ps1', 'page-expressions.ps1')) {
    $borrowedPath = Join-Path $dpadDir $borrowed
    if (-not (Test-Path -LiteralPath $borrowedPath)) { Write-UnfinishedSteps -Steps $Steps -Ledger $stepLedger; Write-Host "missing $borrowedPath"; exit 1 }
    . $borrowedPath
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
$publishDir = Split-Path -Parent $MediaStation
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "page\drivers\$Service\manifest.json"))) { Stop-CouldNotRun "the publish has no manifest of the $Service driver" }
foreach ($required in @($appsPath, $inputPath, $focusSource, $textFocusSource)) { if (-not (Test-Path -LiteralPath $required)) { Stop-CouldNotRun "$required does not exist" } }
$focusText = Get-Content -LiteralPath $focusSource -Raw -Encoding UTF8
$ringMatch = [regex]::Match($focusText, "FOCUS_RING = '([^']+)'")
if (-not $ringMatch.Success) { Stop-CouldNotRun "no FOCUS_RING in $focusSource" }
$textFocusText = Get-Content -LiteralPath $textFocusSource -Raw -Encoding UTF8
$caretMatch = [regex]::Match($textFocusText, "INPUT_ACTIVE_CARET = '#([0-9A-F]{6})'")
$lineMatch = [regex]::Match($textFocusText, "INPUT_ACTIVE_UNDERLINE = 'inset 0 -2px 0 #([0-9A-F]{6})'")
if (-not $caretMatch.Success -or -not $lineMatch.Success) { Stop-CouldNotRun "no input-active token in $textFocusSource" }
function ConvertTo-Rgb { param([string]$Hex) return 'rgb({0}, {1}, {2})' -f [Convert]::ToInt32($Hex.Substring(0, 2), 16), [Convert]::ToInt32($Hex.Substring(2, 2), 16), [Convert]::ToInt32($Hex.Substring(4, 2), 16) }
$InputActiveCaret = ConvertTo-Rgb -Hex $caretMatch.Groups[1].Value
$InputActiveShadow = '{0} 0px -2px 0px 0px inset' -f (ConvertTo-Rgb -Hex $lineMatch.Groups[1].Value)
$StateExpression = $StateTemplate.Replace('__RING__', $ringMatch.Groups[1].Value).Replace('__KEY__', $LastProfileKey)
$MarkExpression = $MarkTemplate.Replace('__RING__', $ringMatch.Groups[1].Value)
# Ticket 13.13: the ring of a card before F2 and after the keyboard without a field closed. The `href`, the row index and the rectangle are kept on the page
# (`console.info.msBareRing`, the recorder of the check) and compared there; only booleans, counts and a distance in px leave it.
$BareRingTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const el = ringed[0] || null;
  const rows = [...document.querySelectorAll(ROW)];
  const row = el ? el.closest(ROW) : null;
  const box = el ? el.getBoundingClientRect() : null;
  const here = { href: el ? el.getAttribute('href') : null, rowIndex: row ? rows.indexOf(row) : -1, rect: box ? [box.left, box.top, box.right, box.bottom] : null };
  if (__MARK__) console.info.msBareRing = here;
  const mark = console.info.msBareRing || null;
  return JSON.stringify({
    ringCount: ringed.length,
    onCard: !!el && el.matches(CARD) && here.href !== null && here.rowIndex >= 0,
    sameHref: !!mark && here.href !== null && here.href === mark.href,
    sameRow: !!mark && here.rowIndex >= 0 && here.rowIndex === mark.rowIndex,
    maxShift: mark && mark.rect && here.rect ? Math.max(...here.rect.map((v, i) => Math.abs(v - mark.rect[i]))) : null
  });
})()
'@
$BareRingMarkExpression = $BareRingTemplate.Replace('__RING__', $ringMatch.Groups[1].Value).Replace('__MARK__', 'true')
$BareRingReadExpression = $BareRingTemplate.Replace('__RING__', $ringMatch.Groups[1].Value).Replace('__MARK__', 'false')
# Ticket 13.13 (DW-299): the facts of the search field after the page gave it the focus: values of the page compared on the page, the length only leaves it.
$SearchFieldFactsExpression = "(()=>{const f=document.querySelector('input[data-uia=`"navigation+actions+search+input`"]');if(!f)return JSON.stringify({found:false});return JSON.stringify({found:true,activeIsField:document.activeElement===f,caretAtEnd:f.selectionStart===f.value.length&&f.selectionEnd===f.value.length,length:f.value.length});})()"
# Ticket 13.13 (J3): the ring stands on the first visible result of the gallery.
$FirstResultRingExpression = @'
(() => {
  const CARD = 'a[data-uia$="-card"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const first = [...document.querySelectorAll('[data-uia="gallery"] ' + CARD)].find((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; }) || null;
  const field = document.querySelector('input[data-uia="navigation+actions+search+input"]');
  return JSON.stringify({ ringCount: ringed.length, onFirst: !!first && ringed[0] === first, firstInView: !!first, ringUia: ringed[0] ? ringed[0].getAttribute('data-uia') : null, fieldFocused: !!field && document.activeElement === field });
})()
'@
$FirstResultRingExpression = $FirstResultRingExpression.Replace('__RING__', $ringMatch.Groups[1].Value)
$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
if (-not (Test-Path -LiteralPath $sourceProfile)) { Stop-CouldNotRun "no profile to copy: $sourceProfile" -StepReason 'no-profile' }
if (@(Get-BrowserProcesses | Where-Object { Test-UsesProfile -CommandLine $_.CommandLine -Dir $sourceProfile }).Count -gt 0) { Stop-CouldNotRun "$sourceProfile is in use; close its browser and retry" -StepReason 'busy' }
if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun "port $CdpPort is already listening; free it and retry" -StepReason 'busy' }
if ((Split-Path -Leaf $profileDir) -ne 'netflix-osk-check' -or $profileDir -ieq $sourceProfile) { throw "Refusing to use profile $profileDir." }

$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }
$RepeatIntervalMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.repeatIntervalMs) { [int]$inputConfig.timing.repeatIntervalMs } else { 120 }
# A hold of LongPressMs + 2.5 intervals on "Usun" deletes on the threshold and on 2 repeats: 3, plus one for the jitter of the injected hold. More is a series
# that did not stop at the release (review of 8.16).
$MaxHoldDeletions = 1 + 2 + 1
$vks = @{}
foreach ($kind in 'left', 'right', 'up', 'down', 'ok', 'home', 'back', 'keyboard') {
    $vks[$kind] = Get-KeyCode -Kind $kind
    if ($null -eq $vks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
}

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; browser = $Browser }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

# --- Functions of this check. ---

function Get-OskState {
    # What the log says about the keyboard so far: the counts and the last close.
    $opened = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened')
    $closed = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskClosed')
    return [pscustomobject]@{ opened = $opened.Count; closed = $closed.Count; lastClose = $(if ($closed.Count -gt 0) { [string]$closed[-1].data.reason } else { '' }); open = ($opened.Count -gt $closed.Count) }
}

function Get-FocusLostCount {
    # `pageTextFocusHandled` entries that end a field in the active app (ticket 8.8, DW-227): with the keyboard open each one closes it with `textFocusLost`.
    return @(Get-RunEntries -ProcessId $app.Id -Msg 'pageTextFocusHandled' | Where-Object { $_.data.active -eq $false -and $_.data.ignored -ne $true }).Count
}

function Get-OskPageActiveCount {
    # `osk{active:true}` messages the host delivered to the page (DW-112: one per show and one more per new document while the keyboard is open).
    return @(Get-RunEntries -ProcessId $app.Id -Msg 'pageOskDelivered' | Where-Object { $_.data.active -eq $true }).Count
}

function Install-FocusRecorder {
    # Ticket 8.9 (DW-110): what Chromium fires when the window loses and regains its activation. Capture listeners on `window` for `focusin`, `focusout`, `focus`
    # and `blur`, kept on the wrapper of console.info like the other recorder (no key on window): per event the kind, the local name of the target (`window` for
    # the window itself), whether the target is `document.activeElement` and `document.hasFocus()`. No value of a field is read. Returns the number of events so far.
    return [int](Invoke-PageEvaluate -Expression "(()=>{const f=console.info;if(!Array.isArray(f.msFocusLog)){f.msFocusLog=[];const rec=(k)=>(e)=>{const t=e.target;const node=!!t&&typeof t.nodeType==='number';f.msFocusLog.push({k:k,n:node?(t.localName||'node'):'window',a:node&&document.activeElement===t,h:document.hasFocus()});if(f.msFocusLog.length>400)f.msFocusLog.shift();};for(const k of ['focusin','focusout','focus','blur'])window.addEventListener(k,rec(k),true);}return f.msFocusLog.length;})()")
}

function Get-FocusEvents {
    # The events recorded after the first `$Skip`, as objects; an empty list when the recorder is not in this document.
    param([int]$Skip = 0)
    $json = Invoke-PageEvaluate -Expression "JSON.stringify(Array.isArray(console.info.msFocusLog)?console.info.msFocusLog:[])"
    return @(($json | ConvertFrom-Json) | Select-Object -Skip $Skip)
}

function Format-FocusEvents {
    param([object[]]$Events)
    return (@($Events) | ForEach-Object { '{0}:{1}{2}{3}' -f $_.k, $_.n, $(if ($_.a) { '*' } else { '' }), $(if ($_.h) { '+' } else { '-' }) }) -join ' '
}

function Get-TextFocusFacts {
    # `pageTextFocusHandled` entries after the first $Skip: the fact and whether the Orchestrator ignored it (AD-7, "Kierunek DW-110").
    param([int]$Skip = 0)
    return @(Get-RunEntries -ProcessId $app.Id -Msg 'pageTextFocusHandled' | Select-Object -Skip $Skip | ForEach-Object { [pscustomobject]@{ active = ($_.data.active -eq $true); ignored = ($_.data.ignored -eq $true) } })
}

function Format-TextFocusFacts {
    param([object[]]$Facts)
    return (@($Facts) | ForEach-Object { '{0}{1}' -f $(if ($_.active) { 'true' } else { 'false' }), $(if ($_.ignored) { '(ignored)' } else { '' }) }) -join ' '
}

function Set-FieldFocusInBackground {
    # Ticket 8.9 (DW-110): a field that has the focus while the window has no activation. A plain `focus()` there fires no `focusin` (Chromium waits for the
    # activation), so the check borrows what DevTools does: its own CDP connection turns focus emulation on (`Emulation.setFocusEmulationEnabled`, never sent by
    # the product, AD-1), focuses the field, holds for $HoldMs so the page's `focusin` and the host's `textFocus` go through, and turns it off again. The
    # connection is closed at the end, which also drops the override. Returns whether the field is `activeElement`; $false on any CDP failure.
    param([int]$HoldMs = 1500)
    $cts = New-Object System.Threading.CancellationTokenSource 20000
    $socket = $null
    $focusExpression = "(()=>{const f=document.querySelector('input[data-uia=`"$FieldUia`"]');if(!f)return false;f.focus();return document.activeElement===f;})()"
    try {
        $socket = Open-CdpSocket -Token $cts.Token
        $send = {
            param([int]$Id, [string]$Method, [hashtable]$Parameters)
            $request = @{ id = $Id; method = $Method; params = $Parameters } | ConvertTo-Json -Compress -Depth 5
            $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
            [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
            $buffer = New-Object byte[] 65536
            $text = New-Object System.Text.StringBuilder
            do {
                $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
                [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
            } while (-not $received.EndOfMessage)
            return ($text.ToString() | ConvertFrom-Json)
        }
        $on = & $send 1 'Emulation.setFocusEmulationEnabled' @{ enabled = $true }
        if ($null -ne $on.error) { return $false }
        $focused = & $send 2 'Runtime.evaluate' @{ expression = $focusExpression; returnByValue = $true }
        Start-Sleep -Milliseconds $HoldMs
        [void](& $send 3 'Emulation.setFocusEmulationEnabled' @{ enabled = $false })
        return ($focused.result.result.value -eq $true)
    }
    catch { return $false }
    finally {
        if ($null -ne $socket) { $socket.Abort(); $socket.Dispose() }
        $cts.Dispose()
    }
}

function Get-WindowVisible { return $native::IsWindowVisible($oskWindow) }

function Test-FrontIsEdge {
    $front = Get-Foreground
    $name = ''
    try { $name = [string](Get-Process -Id $front.pid -ErrorAction Stop).ProcessName } catch { $name = '' }
    return ($name -ieq 'msedge')
}

function Get-ShellOskSnapshotCount {
    # `snapshotPublished` entries with `shellOsk` of the given value (ticket 8.25): the Shell is told when the keyboard stands over the home screen.
    param([bool]$Value)
    return @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished' | Where-Object { $null -ne $_.data.PSObject.Properties['shellOsk'] -and $_.data.shellOsk -eq $Value }).Count
}

function Get-OskPageState {
    # The page's own view: DOM focus of the window and of the field, the ring, the address' typed text compared on the page only.
    $facts = (Invoke-PageEvaluate -Expression "JSON.stringify({hasFocus:document.hasFocus(),visibility:document.visibilityState,onSearch:/^\/search/.test(location.pathname),query:new URLSearchParams(location.search).get('q')===null?-1:new URLSearchParams(location.search).get('q').length})") | ConvertFrom-Json
    $state = Get-State
    $style = (Invoke-PageEvaluate -Expression $FieldStyleExpression)
    $fieldStyle = if ($style -ceq 'null') { $null } else { $style | ConvertFrom-Json }
    return [pscustomobject]@{ hasFocus = $facts.hasFocus; visibility = $facts.visibility; onSearch = $facts.onSearch; queryLength = $facts.query; activeIsField = $state.activeIsField; ringCount = $state.ringCount; focusin = $state.focusin; style = $fieldStyle; state = $state }
}

function ConvertTo-JsString {
    # A JavaScript string literal of only \uXXXX escapes, so a space or a Polish letter survives the expression and the script holds no such text.
    param([string]$Text)
    return "'" + ((@($Text.ToCharArray()) | ForEach-Object { '\u{0:x4}' -f [int]$_ }) -join '') + "'"
}

function Test-QueryIs {
    # The typed text compared on the page: the text never leaves it.
    param([string]$Expected)
    return (Invoke-PageEvaluate -Expression ("new URLSearchParams(location.search).get('q')===" + (ConvertTo-JsString -Text $Expected))) -eq $true
}

function Get-QueryLength {
    # The length of the typed text, measured on the page: the text never leaves it. -1 when the address has no `q`; -EmptyAsZero counts that as 0, because
    # the page drops `q` from the address when the field is emptied (the deletion counts of 4.7c and 4c).
    param([switch]$EmptyAsZero)
    $length = [int](Invoke-PageEvaluate -Expression "(function(){var q=new URLSearchParams(location.search).get('q');return q===null?-1:q.length})()")
    if ($EmptyAsZero -and $length -lt 0) { return 0 }
    return $length
}

function Test-QueryIsPrefixOf {
    # Whether the typed text is a prefix of Full (deleting from the end leaves one), compared on the page.
    param([string]$Full)
    return (Invoke-PageEvaluate -Expression ("(" + (ConvertTo-JsString -Text $Full) + ").startsWith(new URLSearchParams(location.search).get('q')||'')")) -eq $true
}

function Invoke-MouseClick {
    # A click of the left button: the press and the release 60 ms apart, well below the long-press threshold.
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
}

function Invoke-MouseHold {
    # The left button held for HoldMs and released; the cursor stays where it is.
    param([int]$HoldMs, [scriptblock]$WhileHeld)
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    # The release is in `finally`: a block that throws must not leave the button down for the steps after it (and the desktop).
    try {
        Start-Sleep -Milliseconds $HoldMs
        if ($null -ne $WhileHeld) { & $WhileHeld }
    }
    finally { $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero) }
}

function Press-OskKey {
    # One key while the panel is open: one new `oskActionApplied` (no Event reaches the page). Returns the new entry. -Long holds OK past the long-press
    # threshold of input.json: the product sends one `long` Action and, in `osk`, an OK `repeat` every interval until the key-up (ticket 8.16). Off "Usun"
    # those repeats change nothing and leave no entry, so -Long is for the keys that are not "Usun" (4c holds OK on "Usun" itself).
    param([string]$Key, [string]$Step, [switch]$Long)
    $before = Get-Count -App $app -Msg 'oskActionApplied'
    Note "injected $Key$(if ($Long) { ' (long)' }), $Step"
    if ($Long) { Send-Key -Vk $vks[$Key] -HoldMs ($LongPressMs + 300) } else { Send-Key -Vk $vks[$Key] }
    if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'oskActionApplied') -gt $before })) { Problem "${Step}: no oskActionApplied within 3 s of $Key"; return $null }
    Start-Sleep -Milliseconds 120
    return @(Get-RunEntries -ProcessId $app.Id -Msg 'oskActionApplied' | Select-Object -Skip $before)[0]
}

function Invoke-OskWalk {
    # The keys of a walk, one `oskActionApplied` each. An item is a key name, or `long-ok`; the entry of the last key is returned.
    param([string[]]$Keys, [string]$Step)
    $last = $null
    foreach ($item in $Keys) {
        $last = if ($item -ceq 'long-ok') { Press-OskKey -Key 'ok' -Step $Step -Long } else { Press-OskKey -Key $item -Step $Step }
    }
    return $last
}

function Assert-Field {
    # What the field holds, judged on the page within 3 s; the expected text is never printed or written, only its length and whether it matched.
    param([string]$Expected, [string]$Step)
    $seen = Wait-For -Seconds $TypeSeconds -Condition { Test-QueryIs -Expected $Expected }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-field"; length = $Expected.Length; matched = $seen })
    Note ("{0}: the field holds the expected {1} characters: {2}" -f $Step, $Expected.Length, $seen)
    if (-not $seen) { Problem "${Step}: /search?q= does not hold the expected text within $TypeSeconds s" }
}

function Get-PageKeydown { return [int](Get-PageFacts).keydown }

function Wait-OskOpened {
    param([int]$Before, [string]$Step, [double]$Seconds = 4)
    $opened = Wait-For -Seconds $Seconds -Condition { (Get-Count -App $app -Msg 'oskOpened') -gt $Before }
    if (-not $opened) { Problem "${Step}: no oskOpened within $Seconds s of OK on the field" }
    return $opened
}

function Open-OskByDpad {
    # From wherever the ring is on a page with the header: up to the header, right to the search icon or the field, OK. Returns the `oskOpened` count before.
    param([string]$Step)
    $state = Get-State
    $guard = 0
    while (($state.inNav -ne $true -or $state.ringCount -ne 1) -and $guard -lt 12) {
        $state = Press-Arrow -App $app -Key 'up'
        $guard++
    }
    if ($state.inNav -ne $true) { throw "${Step}: the ring is not in the header after $guard x up, on $($state.uia)" }
    $guard = 0
    while ($state.uia -cne $IconUia -and $state.uia -cne $FieldUia -and $guard -lt 12) {
        $state = Press-Arrow -App $app -Key 'right'
        $guard++
    }
    if ($state.uia -cne $IconUia -and $state.uia -cne $FieldUia) { throw "${Step}: the ring did not reach the search icon or the field, it is on $($state.uia), so OK is not pressed" }
    $openedBefore = Get-Count -App $app -Msg 'oskOpened'
    $deliveredBefore = Get-Count -App $app -Msg 'pageActionDelivered'
    Note "injected ok on the search $(if ($state.uia -ceq $IconUia) { 'icon' } else { 'field' }), $Step"
    Send-Key -Vk $vks['ok']
    Assert-OneDelivered -App $app -Key 'ok' -Before $deliveredBefore -Step "$Step-ok"
    return $openedBefore
}

function Assert-OskShown {
    # The window of the product is on screen, over the page, which keeps the foreground, the focus and the field.
    param([string]$Step, [int]$ShownBefore)
    if (-not (Wait-For -Seconds 3 -Condition { (Get-WindowVisible) })) { Problem "${Step}: the keyboard window is not visible within 3 s of oskOpened" }
    if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'oskWindowShown') -gt $ShownBefore })) { Problem "${Step}: no oskWindowShown entry of the WindowManager" }
    Start-Sleep -Milliseconds 500
    $shown = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskWindowShown' | Select-Object -Skip $ShownBefore)
    foreach ($entry in $shown) {
        Note ("{0}: window shown, queued {1} ms, visible {2} ms, result {3}" -f $Step, $entry.data.queuedMs, $entry.data.visibleMs, $entry.data.result)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-window-shown"; queuedMs = $entry.data.queuedMs; visibleMs = $entry.data.visibleMs; result = $entry.data.result })
        if ($entry.data.result -cne 'completed') { Problem "${Step}: oskWindowShown result $($entry.data.result)" }
    }
}

function Get-PanelPoints {
    $rect = New-Object OskCheck.Native+RECT
    [void]$native::GetWindowRect($oskWindow, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    $points = @(
        @{ name = 'center'; x = $rect.Left + [int]($width * 0.5); y = $rect.Top + [int]($height * 0.5) },
        @{ name = 'top-left'; x = $rect.Left + [int]($width * 0.1); y = $rect.Top + [int]($height * 0.15) },
        @{ name = 'top-right'; x = $rect.Left + [int]($width * 0.9); y = $rect.Top + [int]($height * 0.15) },
        @{ name = 'bottom-left'; x = $rect.Left + [int]($width * 0.1); y = $rect.Top + [int]($height * 0.85) },
        @{ name = 'bottom-right'; x = $rect.Left + [int]($width * 0.9); y = $rect.Top + [int]($height * 0.85) }
    )
    return [pscustomobject]@{ rect = $rect; width = $width; height = $height; points = $points }
}

function Assert-M1 {
    param([string]$Step)
    $panel = Get-PanelPoints
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-m1-rect"; left = $panel.rect.Left; top = $panel.rect.Top; width = $panel.width; height = $panel.height })
    if ($panel.width -le 0 -or $panel.height -le 0) { Problem "${Step}: the keyboard window has no size"; return }
    foreach ($point in $panel.points) {
        $pt = New-Object OskCheck.Native+POINT
        $pt.X = $point.x; $pt.Y = $point.y
        $hit = $native::WindowFromPoint($pt)
        $root = $native::GetAncestor($hit, $GA_ROOT)
        Note ("{0}: M1 {1} ({2},{3}) -> root {4}" -f $Step, $point.name, $point.x, $point.y, $(if ($root -eq $oskWindow) { 'the keyboard window' } else { 'another window' }))
        if ($root -ne $oskWindow) { Problem "${Step}: M1 $($point.name): the window under the point is not the keyboard window" }
    }
    # Just above the panel is the page, which proves the five hits above are the panel and not a full-screen window.
    $above = New-Object OskCheck.Native+POINT
    $above.X = $panel.rect.Left + [int]($panel.width * 0.5); $above.Y = $panel.rect.Top - 20
    if ($native::GetAncestor($native::WindowFromPoint($above), $GA_ROOT) -eq $oskWindow) { Problem "${Step}: M1: the keyboard window also covers the point above the panel" }
}

function Assert-M2 {
    # The foreground stays with Edge, the page keeps the window focus and the field, which is `input-active` with no ring.
    param([string]$Step, [object]$FrontBefore, [object]$PageBefore)
    $front = Get-Foreground
    $page = Get-OskPageState
    Note ("{0}: M2 foreground {1}, hasFocus {2}, field focus {3}, rings {4}, caret {5}" -f $Step, $(if ($front.hwnd -eq $FrontBefore.hwnd) { 'unchanged' } else { 'CHANGED' }), $page.hasFocus, $page.activeIsField, $page.ringCount, $page.style.caret)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-m2"; foregroundSame = ($front.hwnd -eq $FrontBefore.hwnd); foregroundIsEdge = (Test-FrontIsEdge); hasFocus = $page.hasFocus; activeIsField = $page.activeIsField; ringCount = $page.ringCount; focusin = $page.focusin; style = $page.style })
    if ($front.hwnd -ne $FrontBefore.hwnd) { Problem "${Step}: M2 the foreground changed from $($FrontBefore.hwnd) to $($front.hwnd)" }
    if (-not (Test-FrontIsEdge)) { Problem "${Step}: M2 the foreground is not Edge: $($front | ConvertTo-Json -Compress)" }
    if ($page.hasFocus -ne $true) { Problem "${Step}: M2 document.hasFocus() is $($page.hasFocus)" }
    if ($page.activeIsField -ne $true) { Problem "${Step}: M2 the field lost its DOM focus" }
    if ($page.ringCount -ne 0) { Problem "${Step}: M2 $($page.ringCount) rings with the keyboard open" }
    if ($null -eq $page.style) { Problem "${Step}: M2 no field to read the input-active style from" }
    else {
        if ($page.style.caret -cne $InputActiveCaret) { Problem "${Step}: M2 caret-color is $($page.style.caret), expected $InputActiveCaret" }
        if ($page.style.shadow -cne $InputActiveShadow) { Problem "${Step}: M2 box-shadow is $($page.style.shadow), expected $InputActiveShadow" }
        if ($page.style.outline -cne 'none') { Problem "${Step}: M2 outline-style is $($page.style.outline)" }
    }
    if ($page.focusin -ne $PageBefore.focusin) { Problem "${Step}: M2 focusin moved from $($PageBefore.focusin) to $($page.focusin) while the keyboard took the keys" }
}

function Wait-OskClosed {
    # `oskClosed` with this reason and this `action` (ticket 8.21, DW-285), `osk{false}` delivered by the host, the window hidden. The action is what closed the
    # keyboard: it follows the reason for back, done and keyboard; a Home (reason exit) is named by the caller as 'home'; an empty action with reason exit means
    # no Action closed it, so the entry has no `action` field. After a Back no `ShowShell` and no foreground>background of the app may come with the close or
    # within the budget of Get-ShellAfterBackBudgetMs after it, 1.5 s by default (Assert-NoShellAfterBack), checked after the waits above so their budgets still count from the close. -DeferShellCheck leaves that
    # check to the caller (Complete-BackShellCheck), for a step that measures something at a fixed time after the close and must not be delayed by it.
    param([int]$ClosedBefore, [int]$DeliveredBefore, [string]$Reason, [string]$Step, [string]$Action = '', [switch]$DeferShellCheck)
    $script:pendingBackClose = $null
    if ($Action.Length -eq 0 -and $Reason -cin @('back', 'done', 'keyboard')) { $Action = $Reason }
    $closed = Wait-For -Seconds 4 -Condition { (Get-Count -App $app -Msg 'oskClosed') -gt $ClosedBefore }
    if (-not $closed) { Problem "${Step}: no oskClosed within 4 s"; return }
    $seenAt = [DateTime]::UtcNow
    $last = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskClosed' | Select-Object -Skip $ClosedBefore)[0]
    if ([string]$last.data.reason -cne $Reason) { Problem "${Step}: oskClosed reason $($last.data.reason), expected $Reason" }
    $hasAction = $null -ne $last.data.PSObject.Properties['action']
    if ($Action.Length -gt 0) {
        if (-not $hasAction -or [string]$last.data.action -cne $Action) { Problem "${Step}: oskClosed action $(if ($hasAction) { $last.data.action } else { '(none)' }), expected $Action" }
    }
    elseif ($hasAction) { Problem "${Step}: oskClosed has action $($last.data.action) though no Action closed the keyboard" }
    $told = Wait-For -Seconds 4 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'pageOskDelivered' | Select-Object -Skip $DeliveredBefore | Where-Object { $_.data.active -eq $false }).Count -ge 1 }
    if (-not $told) { Problem "${Step}: no pageOskDelivered {active: false} within 4 s" }
    if (-not (Wait-For -Seconds 3 -Condition { -not (Get-WindowVisible) })) { Problem "${Step}: the keyboard window is still visible 3 s after oskClosed" }
    if ($Reason -ceq 'back') {
        $script:pendingBackClose = @{ ShowId = [string]$last.data.showId; SeenAt = $seenAt; Step = $Step }
        if (-not $DeferShellCheck) { Complete-BackShellCheck }
    }
}

function Test-ShellKeyboard {
    # Ticket 8.25 (AD-8 "Klawiatura bez pola", DW-286): the shell on top, F2 opens the keyboard over the home screen (`oskOpened` without `appId`, `field` false,
    # `snapshotPublished` `shellOsk` true), F2 closes it (`shellOsk` false), F2 opens it again and Home closes it (`oskClosed` reason exit, action home). The shell stays
    # on top and the keyboard window comes and goes with the show. The way back to the app (OK on the tile) is the caller's.
    param([IntPtr]$Shell, [IntPtr]$Window)
    $ignoredBefore = Get-Count -App $app -Msg 'oskIgnored'
    $activatedBefore = Get-Count -App $app -Msg 'oskWindowActivated'
    foreach ($round in 1..2) {
        $label = "shell-osk-$round"
        $openedBefore = Get-Count -App $app -Msg 'oskOpened'
        $shownBefore = Get-Count -App $app -Msg 'oskWindowShown'
        $onBefore = Get-ShellOskSnapshotCount -Value $true
        $offBefore = Get-ShellOskSnapshotCount -Value $false
        Note "injected the keyboard button (F2) over the home screen, $label"
        Send-Key -Vk $vks['keyboard']
        if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { Problem "${label}: no oskOpened on the keyboard button over the home screen"; return }
        $entry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $openedBefore)[0]
        if ($null -ne $entry.data.PSObject.Properties['appId']) { Problem "${label}: oskOpened over the home screen has an appId ($($entry.data.appId))" }
        if ([string]$entry.data.reason -cne 'keyboard' -or $entry.data.field -ne $false) { Problem "${label}: oskOpened reason $($entry.data.reason), field $($entry.data.field); expected keyboard and false" }
        if (-not (Wait-For -Seconds 4 -Condition { (Get-ShellOskSnapshotCount -Value $true) -gt $onBefore })) { Problem "${label}: no snapshotPublished with shellOsk true after the open" }
        Assert-OskShown -Step $label -ShownBefore $shownBefore
        if ((Get-Foreground).hwnd -ne $Shell.ToInt64()) { Problem "${label}: the shell is not on top with the keyboard over it: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        if ($round -eq 1) { Save-Evidence -Stage 'shell-osk' -Window $Window }
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        if ($round -eq 1) {
            Note "injected the keyboard button (F2) to close the keyboard over the home screen, $label"
            Send-Key -Vk $vks['keyboard']
            $expectedReason = 'keyboard'
            $expectedAction = 'keyboard'
        }
        else {
            Note "injected home to close the keyboard over the home screen, $label"
            Send-Key -Vk $vks['home']
            $expectedReason = 'exit'
            $expectedAction = 'home'
        }
        if (-not (Wait-For -Seconds 4 -Condition { (Get-Count -App $app -Msg 'oskClosed') -gt $closedBefore })) { Problem "${label}: no oskClosed within 4 s"; return }
        $last = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskClosed' | Select-Object -Skip $closedBefore)[0]
        if ([string]$last.data.reason -cne $expectedReason -or [string]$last.data.action -cne $expectedAction) { Problem "${label}: oskClosed reason $($last.data.reason) action $($last.data.action), expected $expectedReason and $expectedAction" }
        if ($null -ne $last.data.PSObject.Properties['appId']) { Problem "${label}: oskClosed over the home screen has an appId" }
        if (-not (Wait-For -Seconds 4 -Condition { (Get-ShellOskSnapshotCount -Value $false) -gt $offBefore })) { Problem "${label}: no snapshotPublished with shellOsk false after the close" }
        if (-not (Wait-For -Seconds 3 -Condition { -not (Get-WindowVisible) })) { Problem "${label}: the keyboard window is still visible 3 s after oskClosed" }
        if ((Get-Foreground).hwnd -ne $Shell.ToInt64()) { Problem "${label}: the shell is not on top after the close: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 500
    }
    if ((Get-Count -App $app -Msg 'oskIgnored') -ne $ignoredBefore) { Problem 'shell-osk: the keyboard button over the home screen was ignored (oskIgnored)' }
    if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $activatedBefore) { Problem 'shell-osk: the keyboard window reported an activation over the home screen' }
}

function Complete-BackShellCheck {
    # Runs the Assert-NoShellAfterBack that the last Wait-OskClosed of a Back left pending (none after any other close); a second call does nothing.
    if ($null -eq $script:pendingBackClose) { return }
    $pending = $script:pendingBackClose
    $script:pendingBackClose = $null
    Assert-NoShellAfterBack -ShowId $pending.ShowId -SeenAt $pending.SeenAt -Step $pending.Step
}

function Assert-NoShellAfterBack {
    # Ticket 8.21 (DW-285): a Back that closes the keyboard leaves the app in the foreground. Waits until the budget has passed since the close was seen, then
    # reads the show of that showId with Get-ShellAfterOskClose of the module: no `windowCommand ShowShell`, no `foregroundChanged owner=shell` (ticket 11.17,
    # DW-291) and no `appStateChanged` foreground>background of the app under test, from the show's opening on (the loop logs a step's state change before its
    # oskClosed) up to now. The budget is the longest road to `ShowShell` (ticket 11.17, DW-293): Get-ShellAfterBackBudgetMs of the module with the
    # `foregroundSettleMs` of this config, 1500 ms with the default 300.
    param([string]$ShowId, [DateTime]$SeenAt, [string]$Step)
    $budgetMs = Get-ShellAfterBackBudgetMs -ForegroundSettleMs (Read-ForegroundSettleMs -ConfigDir $configDir)
    $left = $budgetMs - ([DateTime]::UtcNow - $SeenAt).TotalMilliseconds
    if ($left -gt 0) { Start-Sleep -Milliseconds ([int][Math]::Ceiling($left)) }
    $shell = Get-ShellAfterOskClose -Entries @(Get-RunEntries -ProcessId $app.Id) -ShowId $ShowId -AppId $AppId -WindowMs $budgetMs
    if (-not $shell.found) { Problem "${Step}: the oskClosed of show $ShowId was not found in the log"; return }
    if ($shell.showShell -gt 0) { Problem "${Step}: ShowShell with or after Back ($($shell.showShell) windowCommand entries): Back took the app to the shell" }
    if ($shell.leftForeground -gt 0) { Problem "${Step}: $AppId went foreground>background with or after Back" }
    if ($shell.shellForeground -gt 0) { Problem "${Step}: the shell took the foreground (foregroundChanged owner=shell x$($shell.shellForeground)) with or after Back" }
}

function Invoke-PerMonitor {
    # Runs the block with this thread in DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 (-4): window rectangles, the clip and the cursor are then physical pixels
    # of the monitor, the space of the `pt` of the mouse hook. The check itself is system DPI aware, so every call of the cursor step goes through here.
    param([scriptblock]$Script)
    $previous = $native::SetThreadDpiAwarenessContext([IntPtr](-4))
    # Without the context the coordinates are virtualized to the system DPI, so evidence taken here would be in the wrong space (DW-11).
    if ($previous -eq [IntPtr]::Zero) { Problem 'cursor: could not enter the per-monitor DPI context (SetThreadDpiAwarenessContext returned 0)' }
    try { & $Script }
    finally { if ($previous -ne [IntPtr]::Zero) { [void]$native::SetThreadDpiAwarenessContext($previous) } }
}

function Get-SystemClip { return (Invoke-PerMonitor { $r = New-Object OskCheck.Native+RECT; if (-not $native::GetClipCursor([ref]$r)) { Problem 'cursor: GetClipCursor failed' }; $r }) }

function Get-CursorPhysical { return (Invoke-PerMonitor { $p = New-Object OskCheck.Native+POINT; if (-not $native::GetCursorPos([ref]$p)) { Problem 'cursor: GetCursorPos failed' }; [pscustomobject]@{ X = $p.X; Y = $p.Y } }) }

function Move-CursorTo {
    # An injected absolute move, which the mouse hook sees as it sees a gyroscope; X and Y are physical pixels of the primary screen.
    param([int]$X, [int]$Y)
    Invoke-PerMonitor {
        $width = $native::GetSystemMetrics(0)
        $height = $native::GetSystemMetrics(1)
        $nx = [int][math]::Round($X * 65535.0 / ($width - 1))
        $ny = [int][math]::Round($Y * 65535.0 / ($height - 1))
        $native::mouse_event(0x8001, $nx, $ny, 0, [UIntPtr]::Zero)
    }
    Start-Sleep -Milliseconds 80
}

function Move-CursorBy {
    # An injected relative move, as the gyroscope of the remote sends it.
    param([int]$Dx, [int]$Dy)
    $native::mouse_event(1, $Dx, $Dy, 0, [UIntPtr]::Zero)
}

function Get-CursorDrift {
    # The larger of the two axis distances in px between two reads of the cursor.
    param($From, $To)
    return [math]::Max([math]::Abs($To.X - $From.X), [math]::Abs($To.Y - $From.Y))
}

function Install-MouseRecorder {
    # Ticket 8.15: the last `mousemove` the page saw, as CSS client coordinates, on the wrapper of console.info like the other recorders (no key on window).
    # Returns the number of moves so far; nothing of the page content is read.
    return [int](Invoke-PageEvaluate -Expression "(()=>{const f=console.info;if(!f.msMouse){f.msMouse={x:-1,y:-1,n:0};window.addEventListener('mousemove',(e)=>{f.msMouse.x=e.clientX;f.msMouse.y=e.clientY;f.msMouse.n+=1;},true);}return f.msMouse.n;})()")
}

function Get-MouseSeen {
    return (Invoke-PageEvaluate -Expression "JSON.stringify(console.info.msMouse||{x:-1,y:-1,n:0})") | ConvertFrom-Json
}

function Get-ClientCalibration {
    # Ticket 8.15: where the CSS origin of the page is on the screen. The page is system-DPI independent from the check, so the mapping is measured: an injected
    # move to a known physical point, and the client point of the `mousemove` the page then sees. Physical px = origin + CSS px * dpr (per-monitor v2 context,
    # the space of the cursor). The point is the parking point of this check, a strip of the header without cards, so no hover starts here. Needs the keyboard
    # closed: its clip would hold the cursor inside the keyboard. Returns $null (with a problem) when the page saw no move.
    param([int]$ParkX, [int]$ParkY)
    [void](Install-MouseRecorder)
    $before = (Get-MouseSeen).n
    Move-CursorTo -X ($ParkX + 12) -Y ($ParkY + 4)
    Move-CursorTo -X $ParkX -Y $ParkY
    if (-not (Wait-For -Seconds 3 -Condition { (Get-MouseSeen).n -gt $before })) { Problem 'cursor-after: the page saw no mousemove for the calibration move'; return $null }
    Start-Sleep -Milliseconds 150
    $seen = Get-MouseSeen
    $dpr = [double](Invoke-PageEvaluate -Expression 'window.devicePixelRatio')
    if ($dpr -le 0) { Problem 'cursor-after: devicePixelRatio is not positive'; return $null }
    $at = Get-CursorPhysical
    $calibration = [pscustomobject]@{ dpr = $dpr; originX = $at.X - $seen.x * $dpr; originY = $at.Y - $seen.y * $dpr }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-calibration'; dpr = $dpr; parkX = $at.X; parkY = $at.Y; clientX = $seen.x; clientY = $seen.y; originX = $calibration.originX; originY = $calibration.originY })
    return $calibration
}

function ConvertTo-CssPoint {
    param($Calibration, [double]$X, [double]$Y)
    return [pscustomobject]@{ x = ($X - $Calibration.originX) / $Calibration.dpr; y = ($Y - $Calibration.originY) / $Calibration.dpr }
}

function Get-CssPointFacts {
    # What the page has at a CSS point: whether it is inside a result card (the gallery of /search), whether that card has the hover (`:hover`) and whether Netflix's
    # hover preview is open, plus `pointerSheetOn`: whether a constructed sheet with `pointer-events` is adopted by the document and enabled (ticket 8.23, AD-8: the
    # page holds `pointer-events: none` on everything but the root while the cursor is hidden and while the keyboard is open). Only data-uia names and booleans, no
    # title or text. Since ticket 11.17 (DW-276) also `inView`: whether the point is inside the view of the page, because a point outside it has no element and so no hover
    # to see, and the measurement says "not measured" for it instead of a quiet pass.
    # That sheet makes a hit test land on `html`, so `elementFromPoint` would never find a card: ONE synchronous expression turns the sheets that hold `pointer-events`
    # off for the hit test and back on in `finally` (nothing renders in between, so the hover state and the page are as they were). The sheets are told by the
    # content of their rules, which ties this check to the runtime (web/page/runtime/idle-cursor.ts); the script of the page runs in the main world
    # (`Page.addScriptToEvaluateOnNewDocument` without `worldName`), so `document.adoptedStyleSheets` is the one the runtime writes.
    param([double]$X, [double]$Y)
    $cx = $X.ToString([cultureinfo]::InvariantCulture)
    $cy = $Y.ToString([cultureinfo]::InvariantCulture)
    $expression = "(()=>{const held=[...document.adoptedStyleSheets].filter((s)=>{try{return !s.disabled&&[...s.cssRules].some((r)=>r.cssText.includes('pointer-events'));}catch(x){return false;}});let e=null;try{held.forEach((s)=>{s.disabled=true;});e=document.elementFromPoint($cx,$cy);}finally{held.forEach((s)=>{s.disabled=false;});}const card=e?e.closest('a[data-uia`$=`"-card`"]'):null;const root=card?card.closest('[data-uia=`"gallery`"]'):null;const preview=!!document.querySelector('.previewModal--wrapper, [data-uia^=`"preview-modal-container`"]');const inView=$cx>=0&&$cy>=0&&$cx<window.innerWidth&&$cy<window.innerHeight;return JSON.stringify({inView:inView,inCard:!!card,inGallery:!!root,cardHovered:card?card.matches(':hover'):false,pointerSheetOn:held.length>0,previewOpen:preview,hit:e?(e.getAttribute('data-uia')||e.localName):null});})()"
    return (Invoke-PageEvaluate -Expression $expression) | ConvertFrom-Json
}

function Get-ClipEngagement {
    # Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono"): whether the clip of the app is on the keyboard window now. `GetClipCursor` is the clip drawn in by one
    # equal inset of at most the radius (Test-ClipInsetOfWindow of the module; -MinInset 0 also takes the window rectangle itself, the app's rule for a window without a
    # measurable region); the whole screen, a clip of another process or no clip is not engaged. `inset1` asks for the inset of 1..max the rounded window gives.
    param($Rect, [int]$MaxInset)
    $clip = Get-SystemClip
    return [pscustomobject]@{
        clip = $clip
        engaged = (Test-ClipInsetOfWindow -Clip $clip -Rect $Rect -MaxInset $MaxInset).onWindow
        inset1 = (Test-ClipInsetOfWindow -Clip $clip -Rect $Rect -MaxInset $MaxInset -MinInset 1).onWindow
    }
}

function Assert-CursorStill {
    # Ticket 8.23 (AD-8): the product never moves the cursor, so two reads of it around an open, a close or a Back are the same point. Writes the record `Stage`
    # with both points and the drift (the larger axis distance in px) and makes a drift above 0 a problem. `Extra` adds fields to the record. Returns the drift.
    param([string]$Stage, $Before, $After = $null, [hashtable]$Extra = @{})
    if ($null -eq $After) { $After = Get-CursorPhysical }
    $drift = Get-CursorDrift -From $Before -To $After
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; before = @($Before.X, $Before.Y); after = @($After.X, $After.Y); drift = $drift }
    foreach ($key in $Extra.Keys) { $record[$key] = $Extra[$key] }
    Add-Jsonl -Record $record
    Note ("{0}: the cursor was at {1},{2} and is at {3},{4}: drift {5} px" -f $Stage, $Before.X, $Before.Y, $After.X, $After.Y, $drift)
    if ($drift -gt 0) { Problem "${Stage}: the cursor moved $drift px ($($Before.X),$($Before.Y) to $($After.X),$($After.Y)); the product must leave it where it is" }
    return $drift
}

function Get-GalleryCardRects {
    # The CSS rectangles of the result cards (numbers only), one object per card. `return (...) | ConvertFrom-Json` would hand Windows PowerShell 5.1 the whole
    # array as ONE item, so `$card.x` became an array of every card's x and `originX + $card.x * dpr` threw op_Addition (ticket 8.15, E2E attempt 1): the array
    # goes through ForEach-Object, which emits its items one by one in both editions.
    $json = Invoke-PageEvaluate -Expression "JSON.stringify([...document.querySelectorAll('[data-uia=`"gallery`"] a[data-uia`$=`"-card`"]')].map((c)=>{const b=c.getBoundingClientRect();return {x:b.x,y:b.y,w:b.width,h:b.height};}))"
    $cards = $json | ConvertFrom-Json
    return @($cards | ForEach-Object { $_ })
}

function Find-CardPointUnder {
    # A point (physical px) over a result card inside the keyboard rectangle and at least $MarginPx from its edges, so away from the rounded corners (ticket
    # 8.18): the biggest overlap of a card with the shrunk rectangle wins, and the page confirms that a card is at that point. $null when there is none.
    param($Calibration, $Rect, [int]$MarginPx = 60)
    $best = $null
    foreach ($card in @(Get-GalleryCardRects)) {
        $left = [math]::Max($Calibration.originX + $card.x * $Calibration.dpr, $Rect.Left + $MarginPx)
        $top = [math]::Max($Calibration.originY + $card.y * $Calibration.dpr, $Rect.Top + $MarginPx)
        $right = [math]::Min($Calibration.originX + ($card.x + $card.w) * $Calibration.dpr, $Rect.Right - $MarginPx)
        $bottom = [math]::Min($Calibration.originY + ($card.y + $card.h) * $Calibration.dpr, $Rect.Bottom - $MarginPx)
        if ($right - $left -lt 8 -or $bottom - $top -lt 8) { continue }
        $area = ($right - $left) * ($bottom - $top)
        if ($null -eq $best -or $area -gt $best.area) { $best = [pscustomobject]@{ x = [int][math]::Round(($left + $right) / 2); y = [int][math]::Round(($top + $bottom) / 2); area = $area } }
    }
    if ($null -eq $best) { return $null }
    $css = ConvertTo-CssPoint -Calibration $Calibration -X $best.x -Y $best.y
    if (-not (Get-CssPointFacts -X $css.x -Y $css.y).inCard) { return $null }
    return $best
}

function Get-CursorFlags {
    # `GetCursorInfo`: whether the system shows the cursor (CURSOR_SHOWING = 1) and whether its handle is zero, for the evidence only.
    $info = New-Object OskCheck.Native+CURSORINFO
    $info.cbSize = [System.Runtime.InteropServices.Marshal]::SizeOf([type]'OskCheck.Native+CURSORINFO')
    if (-not $native::GetCursorInfo([ref]$info)) { return [pscustomobject]@{ ok = $false; flags = 0; handleZero = $true } }
    return [pscustomobject]@{ ok = $true; flags = $info.flags; handleZero = ($info.hCursor -eq [IntPtr]::Zero) }
}

function Test-InRect {
    # The rectangle of a window: the right and bottom edges are outside, like the clip.
    param($Point, $Rect)
    return ($Point.X -ge $Rect.Left -and $Point.X -lt $Rect.Right -and $Point.Y -ge $Rect.Top -and $Point.Y -lt $Rect.Bottom)
}

function Get-CornerClickProblems {
    # Ticket 11.17 (DW-275), pure: the problems of one corner click of step 4.6 from what was measured around it. `Record`: name, atX, atY, onKeyboard (the keyboard
    # window is under the cursor), movesBase and pageMoves (the mousemove recorder of the page and what it counted, a negative number means the recorder was not in the
    # page), clicksBefore and pageClicks (the same for clicks), closed (`oskClosed` entries since the click), open, focusLost, fieldFocused, fieldIsMarker, applied
    # (`oskPointerApplied` entries that typed, deleted or closed). Returns { problems; keyboardClosed }: after a close the corner checks that need the open keyboard
    # (the field, the applied entries) are not made, and the caller skips the corners after it. Today the live click never reaches the page, because the clip corner is
    # in the rounded region; this is the check that would see it do so, and its red fixture (a click counted by the page) is in tools/check-run-entries.ps1.
    param($Record)
    $problems = New-Object System.Collections.Generic.List[string]
    $name = [string]$Record.name
    if (-not $Record.onKeyboard) { $problems.Add("cursor: pushed $name the cursor at $($Record.atX),$($Record.atY) is not over the keyboard window (the page underneath would get the move)") }
    if ([int]$Record.movesBase -lt 0 -or [int]$Record.pageMoves -lt 0) { $problems.Add("cursor: the mousemove recorder was not in the page for the $name corner") }
    elseif ([int]$Record.pageMoves -gt 0) { $problems.Add("cursor: the page saw $($Record.pageMoves) mousemove while the cursor was pushed into the corners of the clip (the $name corner)") }
    if ([int]$Record.clicksBefore -lt 0 -or [int]$Record.pageClicks -lt 0) { $problems.Add("cursor: the click recorder was not in the page for the $name corner") }
    elseif ([int]$Record.pageClicks -gt 0) { $problems.Add("cursor: a click in the $name corner reached the page") }
    if ([int]$Record.closed -gt 0 -or -not $Record.open) {
        $problems.Add("cursor: a click in the $name corner closed the keyboard")
        return [pscustomobject]@{ problems = $problems.ToArray(); keyboardClosed = $true }
    }
    if ([int]$Record.focusLost -gt 0) { $problems.Add("cursor: a click in the $name corner ended the field") }
    if ($Record.fieldFocused -ne $true) { $problems.Add("cursor: a click in the $name corner blurred the field") }
    if (-not $Record.fieldIsMarker) { $problems.Add("cursor: a click in the $name corner changed the field") }
    if ([int]$Record.applied -gt 0) { $problems.Add("cursor: a click in the $name corner was applied by the keyboard") }
    return [pscustomobject]@{ problems = $problems.ToArray(); keyboardClosed = $false }
}

function Get-DoneHoldProblems {
    # Ticket 11.17 (DW-280), pure: "Gotowe" held past the long-press threshold, by the mouse (4.7b, -Label cursor-hold-done) or by OK (4.7d, -Label ok-hold-done),
    # does nothing: the keyboard stays open and nothing closes, types or deletes. `Entries` are the `oskPointerApplied` (mouse) or `oskActionApplied` (OK) entries
    # since the hold (fields `close`, `typed`, `deleted`); `Closed` the `oskClosed` entries since it, `Open` whether the keyboard is open, `FieldIsMarker` whether
    # the field is as before.
    param([string]$Label, [int]$Closed, [bool]$Open, [object[]]$Entries = @(), [bool]$FieldIsMarker)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Closed -gt 0 -or -not $Open) { $problems.Add("${Label}: ""Gotowe"" held past the threshold closed the keyboard") }
    if (@($Entries | Where-Object { $_.data.typed -eq $true -or $_.data.deleted -eq $true -or ($null -ne $_.data.close -and $_.data.close -ne $false) }).Count -gt 0) { $problems.Add("${Label}: the hold on ""Gotowe"" closed, typed or deleted") }
    if (-not $FieldIsMarker) { $problems.Add("${Label}: the field changed") }
    return $problems.ToArray()
}

function Get-SeriesExitFindings {
    # Ticket 11.17 (DW-280, E2E attempt 1, DW-339), pure: the verdict of 4.7e in two lists. The button held on "Usun" runs the series of deletions, and the cursor that
    # leaves the window in the middle of it should end the series (`Leave` ends the hold, ticket 8.16). `AtExit`, `AfterExit` and `Later` are the deletions logged when
    # the cursor left, after waiting several intervals outside, and after the release (also outside); `Dropped` the characters the field lost in all; `PageClicks` the
    # clicks the page saw. `productGap` is what the live run of attempt 1 showed the product did not do before ticket 13.14 (DW-339, now a Problem like the other list): at most one deletion
    # may come after the exit (a term already due), none after that, and the series went on after both (the log of attempt 1: 7 and 14 deletions, the last one when the cursor came back; the time of the release
    # comes from the code of the check, and the input is synthetic, `mouse_event` and `SetCursorPos`, so the cause, `MouseLeave` and the release not reaching the window,
    # is a suspicion that DW-339 holds). The check names the gap instead of failing on it with the text of a check fault. `problems` is everything that is the check's to
    # judge whatever the product does: the series was not running, a deletion went unlogged, the release reached the page as a click. While the series runs on, the
    # deletions of the log and the length of the field are read a moment apart, so their difference is not judged then (`productGap` not empty), nor when the series
    # emptied a field (`Dropped` equals `LengthBefore`).
    # Independent review of 11.17: `CursorLeft` is whether the cursor, read back after the move, stood outside the window. When it did not, the series that goes on is
    # what a held button does, not the gap of DW-339: that is a problem of the check (the exit was not measured), and nothing goes to `productGap`.
    param([int]$AtExit, [int]$AfterExit, [int]$Later, [int]$Dropped, [int]$PageClicks, [int]$LengthBefore = -1, [bool]$CursorLeft = $true)
    $problems = New-Object System.Collections.Generic.List[string]
    $productGap = New-Object System.Collections.Generic.List[string]
    if (-not $CursorLeft) {
        $problems.Add('cursor-series-exit: the cursor did not leave the window, so the exit of the series was not measured')
        return [pscustomobject]@{ problems = $problems.ToArray(); productGap = $productGap.ToArray() }
    }
    if ($AtExit -lt 1) { $problems.Add('cursor-series-exit: no deletion came before the cursor left the window, so the series was not running') }
    if ($AfterExit - $AtExit -gt 1) { $productGap.Add("cursor-series-exit: the series went on after the cursor left the window ($($AfterExit - $AtExit) deletions after the exit, at most 1 allowed)") }
    if ($Later -ne $AfterExit) { $productGap.Add("cursor-series-exit: the series went on after the release outside the window ($AfterExit, then $Later deletions)") }
    $emptied = ($LengthBefore -gt 0 -and $Dropped -ge $LengthBefore -and $Later -gt $Dropped)
    if ($Dropped -ne $Later -and -not $emptied -and $productGap.Count -eq 0) { $problems.Add("cursor-series-exit: the field lost $Dropped characters but $Later deletions were logged") }
    if ($PageClicks -gt 0) { $problems.Add('cursor-series-exit: the release outside the window reached the page as a click') }
    return [pscustomobject]@{ problems = $problems.ToArray(); productGap = $productGap.ToArray() }
}

function Add-SeriesExitFindings {
    # Ticket 11.17, ticket 13.14: the verdict of Get-SeriesExitFindings into the run. A problem of the check and a gap of the product are both a Problem now: ticket 13.14
    # fixed DW-339 (the port reads the cursor at each term of the hold), so a series that goes on after the exit is a regression, not a known red line. One place, so the
    # two lists stay named apart in the record of the step.
    param([object]$Findings)
    foreach ($seriesProblem in @($Findings.problems)) { Problem $seriesProblem }
    foreach ($seriesGap in @($Findings.productGap)) { Problem $seriesGap }
}

function Get-ShortHoldProblems {
    # Ticket 11.17 (DW-280), pure: the button held on "Usun" for less than the long-press threshold but longer than one repeat interval is a click: exactly one
    # deletion, and no `hold` entry. Thresholds swapped in the code would make it a hold, which this tells (`Deletes` and `Holds` are counts of `oskPointerApplied`
    # entries since the press, `Dropped` the characters the field lost).
    param([int]$Deletes, [int]$Holds, [int]$Dropped)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Holds -gt 0) { $problems.Add("cursor-hold-short: a hold shorter than the threshold logged $Holds hold entries; it must be a click") }
    if ($Deletes -ne 1) { $problems.Add("cursor-hold-short: a hold shorter than the threshold logged $Deletes deletions, expected exactly 1") }
    if ($Dropped -ne 1) { $problems.Add("cursor-hold-short: the field lost $Dropped characters, expected exactly 1") }
    return $problems.ToArray()
}

function Get-BareRingProblems {
    # Ticket 13.13 (AD-8 "Zamkniecie OSK bez pola"), pure: the facts of the page before F2 (`Before`: `ringCount`, `onCard`) and after the keyboard without a field closed
    # (`After`: `ringCount`, `sameHref`, `sameRow`, `maxShift`, the largest distance in px of an edge of the card from its place before). The same card, row and place, one ring.
    param([object]$Before, [object]$After)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($Before.ringCount -ne 1 -or $Before.onCard -ne $true) { $problems.Add("bare-ring: before F2 the page had $($Before.ringCount) rings, on a card $($Before.onCard); the ring was not set up, so the close was not measured"); return $problems.ToArray() }
    if ($After.ringCount -ne 1) { $problems.Add("bare-ring: $($After.ringCount) rings after the keyboard without a field closed, expected 1 (the ring stays where it was)") }
    if ($After.sameHref -ne $true) { $problems.Add('bare-ring: the ring is not on the card of the same href after the close') }
    if ($After.sameRow -ne $true) { $problems.Add('bare-ring: the ring is not in the row of the same index after the close') }
    if ($null -eq $After.maxShift -or [double]$After.maxShift -gt 2) { $problems.Add("bare-ring: the card moved $($After.maxShift) px from its place before the keyboard, expected within 2") }
    return $problems.ToArray()
}

function Get-SearchFieldGivenProblems {
    # Ticket 13.13 (DW-299), pure: on the results the keyboard opened without a field and the page gave the search field the focus. `Gained`: an `oskFieldGained` came within
    # 3 s; `SameShow`: of the same show as the `oskOpened`; `ClosedBetween`: an `oskClosed` came meanwhile; `ActiveIsField` and `CaretAtEnd`: the facts of the page.
    param([bool]$Gained, [bool]$SameShow, [bool]$ClosedBetween, [bool]$ActiveIsField, [bool]$CaretAtEnd)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not $Gained) { $problems.Add('search-field-given: no oskFieldGained within 3 s of the keyboard opening on the results, so the page did not give the field the focus (DW-299)'); return $problems.ToArray() }
    if (-not $SameShow) { $problems.Add('search-field-given: oskFieldGained names another show than the oskOpened') }
    if ($ClosedBetween) { $problems.Add('search-field-given: oskClosed came between oskOpened and oskFieldGained') }
    if (-not $ActiveIsField) { $problems.Add('search-field-given: the search field is not document.activeElement after oskFieldGained') }
    if (-not $CaretAtEnd) { $problems.Add('search-field-given: the caret of the search field is not at the end of its value') }
    return $problems.ToArray()
}

function Get-AfterCloseSampleProblems {
    # Ticket 11.17 (DW-276), pure: the cursor stays where it was when the keyboard closes (ticket 8.23), and the page holds the hover off. `Samples` are the facts of the
    # CSS point of the cursor, taken every 100 ms or so from the close on (`t` ms since it, `inView`, `inCard`, `cardHovered`, `previewOpen`, `pointerSheetOn`).
    # A preview or a hover in ANY sample is a problem, with the time of the first one: a hover that starts and is gone before the one sample of 2.5 s, as the check
    # took it before, was never seen. A point outside the view of the page, no sample, or samples that stop before -MinSpanMs, are "not measured" problems, never a
    # pass. The last sample must still show the sheet with `pointer-events: none`.
    param([string]$Label, [object[]]$Samples = @(), [int]$MinSpanMs = 3000, [int]$MaxGapMs = 500)
    $problems = New-Object System.Collections.Generic.List[string]
    $samples = @($Samples)
    if ($samples.Count -eq 0) { $problems.Add("${Label}: no sample of the cursor point after the close (not measured)"); return $problems.ToArray() }
    # Independent review of 11.17: the first gap is from t = 0 (the start of the watch) to the first sample, so one late sample alone is not a full span.
    $widest = [int]$samples[0].t
    for ($i = 1; $i -lt $samples.Count; $i++) { $widest = [math]::Max($widest, [int]$samples[$i].t - [int]$samples[$i - 1].t) }
    if ($widest -gt $MaxGapMs) { $problems.Add("${Label}: the samples after the close have a gap of $widest ms, more than $MaxGapMs ms, so a short hover could have gone unseen (not measured)") }
    if (@($samples | Where-Object { $_.inView -eq $false }).Count -gt 0) { $problems.Add("${Label}: the cursor point is outside the view of the page, so the hover under it was not measured (not measured)") }
    # A sample with no facts (the page expression gave no inView, cardHovered or previewOpen) measured nothing; it is never a quiet pass.
    $blank = @($samples | Where-Object { $_.inView -isnot [bool] -or $_.cardHovered -isnot [bool] -or $_.previewOpen -isnot [bool] })
    if ($blank.Count -gt 0) { $problems.Add("${Label}: $($blank.Count) samples after the close have no inView, cardHovered or previewOpen fact, first at $([int]$blank[0].t) ms (not measured)") }
    $firstPreview = @($samples | Where-Object { $_.previewOpen -eq $true })
    if ($firstPreview.Count -gt 0) { $problems.Add("${Label}: a hover preview opened under the closed keyboard (first sample at $([int]$firstPreview[0].t) ms after the close)") }
    $firstHover = @($samples | Where-Object { $_.cardHovered -eq $true })
    if ($firstHover.Count -gt 0) { $problems.Add("${Label}: the card under the cursor has the hover after the close (first sample at $([int]$firstHover[0].t) ms after the close)") }
    if ($samples[-1].pointerSheetOn -ne $true) { $problems.Add("${Label}: the page does not hold the sheet with pointer-events none after the close") }
    if ([int]$samples[-1].t -lt $MinSpanMs) { $problems.Add("${Label}: the samples after the close stop at $([int]$samples[-1].t) ms, expected at least $MinSpanMs ms (not measured)") }
    return $problems.ToArray()
}

function Measure-AfterCloseSamples {
    # Ticket 11.17 (DW-276): samples the facts of the CSS point under the cursor (Get-CssPointFacts) every 100 ms until `Watch` (a stopwatch that started when Wait-OskClosed returned)
    # reads -UntilMs, each with a `cursor-after-<round>-sample` record (numbers and booleans only). The cursor is read each time, so a cursor that moved is measured
    # where it stands (its drift is a problem of its own).
    param([string]$Label, $Calibration, $Watch, $Samples, [int]$UntilMs)
    do {
        $at = Get-CursorPhysical
        $css = ConvertTo-CssPoint -Calibration $Calibration -X $at.X -Y $at.Y
        $facts = Get-CssPointFacts -X $css.x -Y $css.y
        $sample = [pscustomobject]@{ t = [int]$Watch.ElapsedMilliseconds; inView = $facts.inView; inCard = $facts.inCard; cardHovered = $facts.cardHovered; previewOpen = $facts.previewOpen; pointerSheetOn = $facts.pointerSheetOn }
        $Samples.Add($sample)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Label-sample"; t = $sample.t; x = $at.X; y = $at.Y; inView = $sample.inView; inCard = $sample.inCard; cardHovered = $sample.cardHovered; previewOpen = $sample.previewOpen; pointerSheetOn = $sample.pointerSheetOn })
        if ($sample.t -ge $UntilMs) { break }
        Start-Sleep -Milliseconds 100
    } while ($true)
}

function Get-PreviewControlProblems {
    # Ticket 11.17 (DW-276), pure: the positive control of the preview detector (step 7, round back). `Wake`: wakeSeen (the two trusted relative moves reached the
    # window). `Samples`: one per step of the control loop, with pointerSheetOn, cardHovered, previewOpen and cursorHandleZero. The hover and the preview are judged
    # over ALL samples (a latch): once the preview opens it covers the card with its modal, so the point is over the modal, `elementFromPoint` no longer finds the card,
    # and the last sample alone has no hover (the red of ticket 11.16 and DW-276). "No hover" is a problem only when no sample had one, "no preview" only when no sample
    # had one. The sheet and the hidden cursor are judged on the last sample, as before.
    param($Wake, [object[]]$Samples = @())
    $problems = New-Object System.Collections.Generic.List[string]
    $samples = @($Samples)
    if (-not $Wake.wakeSeen) { $problems.Add('preview-control: BLOCKED (ticket 8.23): the trusted relative moves did not reach window with the sheet on, so the sheet swallows the mouse; the rule is not softened by the build') }
    if ($samples.Count -eq 0) { $problems.Add('preview-control: no sample of the control loop (not measured)'); return $problems.ToArray() }
    $last = $samples[-1]
    if ($last.pointerSheetOn -eq $true) { $problems.Add('preview-control: the sheet with pointer-events none is still on after the trusted moves') }
    if ($last.cursorHandleZero -eq $true) { $problems.Add('preview-control: the cursor is still hidden after the trusted moves') }
    if (@($samples | Where-Object { $_.cardHovered -eq $true }).Count -eq 0) { $problems.Add('preview-control: the card under the cursor has no hover after the trusted moves') }
    if (@($samples | Where-Object { $_.previewOpen -eq $true }).Count -eq 0) { $problems.Add('preview-control: the preview detector saw no preview over a card') }
    return $problems.ToArray()
}

function Get-ReopenClipVerdict {
    # Ticket 11.17 (DW-298), pure: `reopen-open-back` asks that the clip engages after the reopen "with the cursor inside the keyboard window". The window can stand
    # elsewhere after the reopen (it follows the shell monitor, ticket 11.16), so the question is asked only when the cursor is inside the reopened rectangle; a cursor
    # outside it is not a failure of the clip but a sub-step that was not measured: `notApplicable` names why (the check ends with code 2), `problem` is empty.
    param([string]$Label, [bool]$CursorInside, [bool]$Engaged, [string]$ClipText = '')
    if (-not $CursorInside) { return [pscustomobject]@{ problem = ''; notApplicable = "${Label}: reopen-open-back: the cursor stands outside the reopened keyboard window, so the clip is not expected to engage and the sub-step was not measured" } }
    if (-not $Engaged) { return [pscustomobject]@{ problem = "${Label}: the clip did not engage after the reopen with the cursor inside the keyboard window (GetClipCursor is $ClipText)"; notApplicable = '' } }
    return [pscustomobject]@{ problem = ''; notApplicable = '' }
}

function Test-InInsetBand {
    # Ticket 11.17 (DW-298), pure: is the point in the strip that the corner inset leaves between the left edge of the window rectangle and the engaged clip,
    # x in [Rect.Left, Clip.Left) over the height of the rectangle? A window with no measurable region has no strip (Clip.Left = Rect.Left): no point is in it.
    # Step 4.0 measures "the clip does not engage in the band" only when the cursor really stood there.
    param($Point, $Rect, $Clip)
    return ($Point.X -ge $Rect.Left -and $Point.X -lt $Clip.Left -and $Point.Y -ge $Rect.Top -and $Point.Y -lt $Rect.Bottom)
}

$script:LandingAttempts = 3

function Measure-CenterLanding {
    # The absolute move to the center, read twice 80 ms apart with this check idle; up to 3 attempts, which end at the first one that rests within 3 px
    # (ticket 8.19, DW-267). A cursor moved by another input source (a gyroscope in a hand, a mouse) shows as drift, not as a space mismatch.
    param([int]$X, [int]$Y)
    $attempts = New-Object System.Collections.Generic.List[object]
    $landing = $null
    for ($attempt = 0; $attempt -lt $script:LandingAttempts; $attempt++) {
        Move-CursorTo -X $X -Y $Y
        $first = Get-CursorPhysical
        Start-Sleep -Milliseconds 80
        $second = Get-CursorPhysical
        $offX = [math]::Abs($first.X - $X)
        $offY = [math]::Abs($first.Y - $Y)
        $attempts.Add([pscustomobject]@{ offX = $offX; offY = $offY; off = [math]::Max($offX, $offY); drift = (Get-CursorDrift -From $first -To $second) })
        $landing = Resolve-CursorLanding -Attempts $attempts.ToArray() -ThresholdPx 3
        if ($landing.verdict -eq 'ok') { break }
    }
    return [pscustomobject]@{ landing = $landing; attempts = $attempts.ToArray() }
}

function Measure-EdgeLanding {
    # Pushes toward one edge, reads twice 80 ms apart; up to 3 attempts, each with its own pushes. `gap` and `drift` come from the two reads, `inside` from
    # the second (a drift does not take the cursor out of the clip, so a read outside the window is a problem of its own). `verdict` is that of
    # Resolve-CursorLanding, or `outside` when the cursor left the window, so the record never blames a hand for a clip that let the cursor out.
    param($Edge, $Rect)
    $attempts = New-Object System.Collections.Generic.List[object]
    $landing = $null
    $inside = $false
    $at = $null
    for ($attempt = 0; $attempt -lt $script:LandingAttempts; $attempt++) {
        for ($push = 0; $push -lt 3; $push++) { Move-CursorBy -Dx $Edge.dx -Dy $Edge.dy; Start-Sleep -Milliseconds 60 }
        Start-Sleep -Milliseconds 120
        $first = Get-CursorPhysical
        Start-Sleep -Milliseconds 80
        $at = Get-CursorPhysical
        $inside = ($at.X -ge $Rect.Left -and $at.X -lt $Rect.Right -and $at.Y -ge $Rect.Top -and $at.Y -lt $Rect.Bottom)
        $gap = switch ($Edge.name) { 'right' { ($Rect.Right - 1) - $first.X } 'left' { $first.X - $Rect.Left } 'down' { ($Rect.Bottom - 1) - $first.Y } default { $first.Y - $Rect.Top } }
        $attempts.Add([pscustomobject]@{ off = [math]::Abs($gap); drift = (Get-CursorDrift -From $first -To $at) })
        $landing = Resolve-CursorLanding -Attempts $attempts.ToArray() -ThresholdPx 1
        if ($landing.verdict -eq 'ok' -or -not $inside) { break }
    }
    $verdict = if ($inside) { $landing.verdict } else { 'outside' }
    return [pscustomobject]@{ landing = $landing; verdict = $verdict; attempts = $attempts.ToArray(); inside = $inside; at = $at }
}

function Format-LandingAttempts {
    param([object[]]$Attempts)
    return (@($Attempts | ForEach-Object { 'off {0} drift {1}' -f $_.off, $_.drift }) -join '; ')
}

function Install-ClickRecorder {
    # Ticket 8.18 (AD-8, "Narozniki"): the clicks the page sees. Capture listeners on `window` for `pointerdown`, `mousedown` and `click`, with a counter on the
    # wrapper of console.info like the focus recorder; no target and no position are kept. Returns the number of events so far.
    return [int](Invoke-PageEvaluate -Expression "(()=>{const f=console.info;if(typeof f.msClicks!=='number'){f.msClicks=0;for(const k of ['pointerdown','mousedown','click'])window.addEventListener(k,()=>{f.msClicks+=1;},true);}return f.msClicks;})()")
}

function Get-ClickCount {
    # The events of Install-ClickRecorder so far; -1 when the recorder is not in this document.
    return [int](Invoke-PageEvaluate -Expression "typeof console.info.msClicks==='number'?console.info.msClicks:-1")
}

function Move-CursorIntoCorner {
    # Pushes the cursor toward one corner of the window rectangle with relative moves, as a gyroscope does, until it rests on the corner pixel (within 1 px);
    # up to 3 attempts of 3 pushes each. Returns the cursor read and whether it is there.
    param($Corner, $Rect)
    $targetX = if ($Corner.dx -gt 0) { $Rect.Right - 1 } else { $Rect.Left }
    $targetY = if ($Corner.dy -gt 0) { $Rect.Bottom - 1 } else { $Rect.Top }
    $at = $null
    $reached = $false
    for ($attempt = 0; $attempt -lt $script:LandingAttempts -and -not $reached; $attempt++) {
        for ($push = 0; $push -lt 3; $push++) { Move-CursorBy -Dx $Corner.dx -Dy $Corner.dy; Start-Sleep -Milliseconds 60 }
        Start-Sleep -Milliseconds 120
        $at = Get-CursorPhysical
        $reached = ([math]::Abs($at.X - $targetX) -le 1 -and [math]::Abs($at.Y - $targetY) -le 1)
    }
    return [pscustomobject]@{ at = $at; reached = $reached; targetX = $targetX; targetY = $targetY }
}

function Get-RootWindowAt {
    # The root window under a screen point in physical pixels (the space of the clip and the cursor, per-monitor context): what the system hands a mouse
    # move there to. Ticket 8.22: a cursor over a corner of the window rectangle that is outside the rounded region has the page underneath it.
    param([int]$X, [int]$Y)
    return (Invoke-PerMonitor { $pt = New-Object OskCheck.Native+POINT; $pt.X = $X; $pt.Y = $Y; $native::GetAncestor($native::WindowFromPoint($pt), $GA_ROOT) })
}

function Get-FrontWindowOfProcessName {
    return $native::GetForegroundWindow()
}

# --- The run. ---
$app = $null
$tile = [ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Netflix OSK check'; icon = 'netflix.png'; service = $Service; browser = $Browser; cdpPort = $CdpPort }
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
    $app = $script:app
    Start-Sleep -Seconds 2
    $shell = Get-ShellHandle -App $app
    $createdEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskWindowCreated')
    if ($createdEntry.Count -ne 1) { throw "oskWindowCreated x$($createdEntry.Count): the keyboard window is not created at the start" }
    $oskWindow = [IntPtr]([int64]$createdEntry[0].data.hwnd)
    Note "keyboard window $($oskWindow.ToInt64()), shell $($shell.ToInt64())"
    if (-not (Wait-For -Seconds 5 -Condition { -not (Get-WindowVisible) })) { Problem 'start: the keyboard window is visible before any show' }
    $exStyle = $native::GetWindowLong($oskWindow, $GWL_EXSTYLE)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-window-start'; exStyle = $exStyle; visible = (Get-WindowVisible) })
    if (($exStyle -band $WS_EX_NOACTIVATE) -eq 0) { Problem 'start: the keyboard window has no WS_EX_NOACTIVATE' }
    if (($exStyle -band $WS_EX_TOOLWINDOW) -eq 0) { Problem 'start: the keyboard window has no WS_EX_TOOLWINDOW' }
    Set-Front -Handle $shell
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { throw "the shell is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    Note 'injected OK'
    Send-Key -Vk $vks['ok']
    if (-not (Wait-For -Seconds 30 -Condition { (Get-Count -App $app -Msg 'appWindowAttached') -ge 1 })) { throw 'no appWindowAttached within 30s' }
    if (-not (Wait-For -Seconds $HelloSeconds -Condition { (Get-Count -App $app -Msg 'pageHello') -ge 1 })) { Stop-NotApplicable "no pageHello within ${HelloSeconds}s: the page state is unreadable" }
    if (-not (Wait-For -Seconds 15 -Condition { (Get-Count -App $app -Msg 'cdpConnected') -ge 1 })) { Stop-NotApplicable 'no cdpConnected within 15s: the page state is unreadable' }
    $window = [IntPtr]([int64](Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached' | Select-Object -First 1).data.hwnd)

    # The gate: the probe's click on the tile (the product never picks a profile). A gate that does not go away is not applicable.
    $startScreen = Wait-GateOrBrowse
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'start-screen'; screen = $startScreen })
    Set-Front -Handle $window
    if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "the app window is not in the foreground, so no key goes out: $((Get-Foreground) | ConvertTo-Json -Compress)" }
    Start-Sleep -Milliseconds 800
    [void](Wait-Browse)
    Confirm-Recorder
    if (-not (Wait-For -Seconds 15 -Condition { try { Confirm-Recorder; (Get-State).visible -gt 0 } catch { $false } })) { throw 'no card inside the screen within 15 s' }
    Wait-AppFront -Window $window -Step 'browse'
    $edgePid = (Get-Foreground).pid
    # The cursor out of the cards: a card under it opens Netflix's hover preview over its neighbours.
    $windowRect = New-Object OskCheck.Native+RECT
    [void]$native::GetWindowRect($window, [ref]$windowRect)
    [void]$native::SetCursorPos($windowRect.Left + 2, $windowRect.Top + 2)
    Start-Sleep -Milliseconds 500
    # Ticket 8.23: where the cursor stands when the keyboard opens in step 2; the product leaves it there.
    $browseCursor = Get-CursorPhysical
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'browse'; edgePid = $edgePid })

    # 1b. The keyboard button over a page without a field (ticket 8.25, AD-8 "Klawiatura bez pola", DW-286): F2 opens the keyboard, the panel works, nothing is typed.
    Enter-Step -Id '1b' -Title 'the keyboard button over a page without a field (ticket 8.25)'
    $bareFront = Get-Foreground
    $bareAddress = [string](Invoke-PageEvaluate -Expression 'location.pathname + location.search')
    $bareKeydownBefore = Get-PageKeydown
    $bareOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
    $bareIgnoredBefore = Get-Count -App $app -Msg 'oskIgnored'
    $bareShownBefore = Get-Count -App $app -Msg 'oskWindowShown'
    $bareActivatedBefore = Get-Count -App $app -Msg 'oskWindowActivated'
    $bareDroppedBefore = (Get-Count -App $app -Msg 'textInsertDropped') + (Get-Count -App $app -Msg 'oskTextDropped')
    # Ticket 13.13: the ring on a card of a row before F2 (the D-pad puts it there), so the close of the keyboard without a field can be seen to give it back.
    $bareRingState = Get-State
    for ($guard = 0; ($bareRingState.ringCount -ne 1 -or [string]$bareRingState.uia -notlike '*-card') -and $guard -lt 3; $guard++) { $bareRingState = Press-Arrow -App $app -Key 'down' }
    $bareRingBefore = (Invoke-PageEvaluate -Expression $BareRingMarkExpression) | ConvertFrom-Json
    Note "bare: the ring before F2: $($bareRingBefore.ringCount) rings, on a card $($bareRingBefore.onCard)"
    Note 'injected the keyboard button (F2) over the page without a field, bare'
    Send-Key -Vk $vks['keyboard']
    if (-not (Wait-OskOpened -Before $bareOpenedBefore -Step 'bare')) { throw 'bare: the keyboard did not open on the keyboard button without a field, so the rest cannot run' }
    $bareEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $bareOpenedBefore)[0]
    if ([string]$bareEntry.data.reason -cne 'keyboard') { Problem "bare: oskOpened reason $($bareEntry.data.reason), expected keyboard" }
    if ($null -eq $bareEntry.data.PSObject.Properties['field'] -or $bareEntry.data.field -ne $false) { Problem "bare: oskOpened field is $($bareEntry.data.field), expected false" }
    if ([string]$bareEntry.data.appId -cne $AppId) { Problem "bare: oskOpened appId $($bareEntry.data.appId), expected $AppId" }
    if ((Get-Count -App $app -Msg 'oskIgnored') -ne $bareIgnoredBefore) { Problem 'bare: the keyboard button over a page without a field was ignored (oskIgnored)' }
    Assert-OskShown -Step 'bare' -ShownBefore $bareShownBefore
    $barePanel = Invoke-PerMonitor { Get-PanelPoints }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'bare-window'; left = $barePanel.rect.Left; top = $barePanel.rect.Top; width = $barePanel.width; height = $barePanel.height })
    Save-Evidence -Stage 'osk-hint' -Window $window
    $bareActionsBefore = Get-Count -App $app -Msg 'oskActionApplied'
    foreach ($i in 0..($Marker.Length - 1)) {
        foreach ($key in $MarkerWalk[$i]) { [void](Press-OskKey -Key $key -Step ('bare-type-{0}' -f $i)) }
    }
    # "Usun" (down x2 to z, right x7) and "Spacja" (down, left): the panel answers each, no sink is called.
    [void](Invoke-OskWalk -Keys (@('down', 'down') + @('right') * 7 + @('ok')) -Step 'bare-delete')
    [void](Invoke-OskWalk -Keys @('down', 'left', 'ok') -Step 'bare-space')
    $bareApplied = (Get-Count -App $app -Msg 'oskActionApplied') - $bareActionsBefore
    Note "bare: the panel applied $bareApplied actions"
    if ($bareApplied -lt 8) { Problem "bare: the panel applied only $bareApplied actions of the walk" }
    Start-Sleep -Milliseconds 500
    if (((Get-Count -App $app -Msg 'textInsertDropped') + (Get-Count -App $app -Msg 'oskTextDropped')) -ne $bareDroppedBefore) { Problem 'bare: the keyboard without a field logged textInsertDropped or oskTextDropped' }
    # Ticket 11.17 (DW-302): a keydown the page saw gets its breakdown, the step and the owner of each key and a `page-keys` record, so the next unstable one shows its cause.
    $bareFacts = Get-PageFacts
    if ([int]$bareFacts.keydown -ne $bareKeydownBefore) { Problem (Get-PageKeysProblem -Step 'bare' -Keydown ([int]$bareFacts.keydown - $bareKeydownBefore) -Facts $bareFacts -Last ([int]$bareFacts.keydown - $bareKeydownBefore) -Suffix ' while the keyboard without a field took the keys') }
    if ([string](Invoke-PageEvaluate -Expression 'location.pathname + location.search') -cne $bareAddress) { Problem 'bare: the address of the page changed while the keyboard without a field took the keys' }
    if ((Get-Foreground).hwnd -ne $bareFront.hwnd) { Problem "bare: the foreground changed to $((Get-Foreground).hwnd)" }
    if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $bareActivatedBefore) { Problem 'bare: the keyboard window reported an activation' }
    $bareClosedBefore = Get-Count -App $app -Msg 'oskClosed'
    $bareDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
    Note 'injected the keyboard button (F2) again, bare close'
    Send-Key -Vk $vks['keyboard']
    Wait-OskClosed -ClosedBefore $bareClosedBefore -DeliveredBefore $bareDeliveredBefore -Reason 'keyboard' -Step 'bare-close'
    Start-Sleep -Milliseconds 800
    # Ticket 13.13 (DW-299): the keyboard without a field gives the ring back to the card it took it from.
    $bareRingAfter = (Invoke-PageEvaluate -Expression $BareRingReadExpression) | ConvertFrom-Json
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'bare-ring-kept'; ringsBefore = $bareRingBefore.ringCount; onCardBefore = $bareRingBefore.onCard; ringsAfter = $bareRingAfter.ringCount; sameHref = $bareRingAfter.sameHref; sameRow = $bareRingAfter.sameRow; maxShift = $bareRingAfter.maxShift })
    foreach ($ringProblem in @(Get-BareRingProblems -Before $bareRingBefore -After $bareRingAfter)) { Problem $ringProblem }

    # 2. Open: M1, M2.
    Enter-Step -Id '2' -Title 'open over the search field (M1, M2)'
    $frontBefore = Get-Foreground
    $pageBefore = Get-OskPageState
    $shownBefore = Get-Count -App $app -Msg 'oskWindowShown'
    $openedBefore = Open-OskByDpad -Step 'open'
    if (-not (Wait-OskOpened -Before $openedBefore -Step 'open')) { throw 'open: the keyboard did not open, so the rest cannot run' }
    $oskEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $openedBefore)[0]
    if ([string]$oskEntry.data.reason -cne 'textFocus') { Problem "open: oskOpened reason $($oskEntry.data.reason), expected textFocus" }
    Assert-OskShown -Step 'open' -ShownBefore $shownBefore
    Assert-M1 -Step 'open'
    # focusin: the OK into the field gave the page one, which is the baseline the keyboard must not move.
    $pageBefore = Get-OskPageState
    Assert-M2 -Step 'open' -FrontBefore $frontBefore -PageBefore $pageBefore
    $fontEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskFont')
    if ($fontEntry.Count -lt 1) { Problem 'open: no oskFont entry after the first show' }
    elseif ([string]$fontEntry[0].data.loaded -cne 'Roboto Flex') { Problem "open: the font WPF loaded is '$($fontEntry[0].data.loaded)', expected Roboto Flex" }
    elseif ([string]$fontEntry[0].data.loadedBody -cne 'Roboto Flex') { Problem "open: the font WPF loaded for the hint is '$($fontEntry[0].data.loadedBody)', expected Roboto Flex" }
    Save-Evidence -Stage 'osk-open' -Window $window
    $focusLostBaseline = Get-FocusLostCount

    # Ticket 8.23 (AD-8, "Kursor stoi tam, gdzie go zostawiono", R14): the keyboard opened with the cursor at the corner of the browser window, outside the keyboard
    # window. The cursor has not moved, and the clip has not engaged (it engages only with the cursor inside the window), so GetClipCursor is not the keyboard window.
    $openPanel = Invoke-PerMonitor { Get-PanelPoints }
    # Ticket 8.25 (AD-9, "Wskazowka bez pola"): the show without a field is the height of the hint row (86 stage pixels, the variants row) taller than this one, +- 2 px.
    $hintExpected = 86 * ($openPanel.width / 1696)
    $hintDelta = $barePanel.height - $openPanel.height
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'hint-height'; bareHeight = $barePanel.height; fieldHeight = $openPanel.height; delta = $hintDelta; expected = [math]::Round($hintExpected, 1) })
    if ([math]::Abs($hintDelta - $hintExpected) -gt 2) { Problem "hint-height: the window without a field is $hintDelta px taller than the one over the field, expected $([math]::Round($hintExpected, 1)) +- 2" }
    $openEngagement = Get-ClipEngagement -Rect $openPanel.rect -MaxInset (Get-MaxClipInset -PanelWidth $openPanel.width)
    $openInside = Test-InRect -Point $browseCursor -Rect $openPanel.rect
    [void](Assert-CursorStill -Stage 'cursor-open' -Before $browseCursor -Extra @{ engaged = $openEngagement.engaged; cursorInsideWindow = $openInside; clip = @($openEngagement.clip.Left, $openEngagement.clip.Top, $openEngagement.clip.Right, $openEngagement.clip.Bottom) })
    if ($openInside) { Problem 'cursor-open: the cursor of the check stands inside the keyboard window, so the open with the cursor outside was not tested' }
    elseif ($openEngagement.engaged) { Problem "cursor-open: the clip is on the keyboard window ($($openEngagement.clip.Left),$($openEngagement.clip.Top),$($openEngagement.clip.Right),$($openEngagement.clip.Bottom)) with the cursor outside it; the clip engages only with the cursor inside" }

    # 3. M3: letters with the D-pad.
    Enter-Step -Id '3' -Title 'letters with the D-pad (M3)'
    $keydownBefore = Get-PageKeydown
    $typedSoFar = ''
    $messageTimes = New-Object System.Collections.Generic.List[double]
    for ($i = 0; $i -lt $Marker.Length; $i++) {
        $letterEntry = $null
        foreach ($key in $MarkerWalk[$i]) {
            $applied = Press-OskKey -Key $key -Step ('type-{0}' -f $i)
            if ($key -eq 'ok') { $letterEntry = $applied }
        }
        $at = [System.Diagnostics.Stopwatch]::StartNew()
        $typedSoFar += $Marker[$i]
        if ($null -ne $letterEntry -and $letterEntry.data.typed -ne $true) { Problem ("type-{0}: OK on the key typed nothing" -f $i) }
        $seen = Wait-For -Seconds $TypeSeconds -Condition { Test-QueryIs -Expected $typedSoFar }
        $messageTimes.Add($at.Elapsed.TotalMilliseconds)
        Note ("type-{0}: address holds {1} letters after {2} ms" -f $i, $typedSoFar.Length, [math]::Round($at.Elapsed.TotalMilliseconds))
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "type-$i"; letters = $typedSoFar.Length; seen = $seen; ms = [math]::Round($at.Elapsed.TotalMilliseconds) })
        if (-not $seen) { Problem ("type-{0}: /search?q= does not hold the {1} letters within {2} s" -f $i, $typedSoFar.Length, $TypeSeconds) }
    }
    $typeFacts = Get-PageFacts
    if ([int]$typeFacts.keydown -ne $keydownBefore) { Problem (Get-PageKeysProblem -Step 'type' -Keydown ([int]$typeFacts.keydown - $keydownBefore) -Facts $typeFacts -Last ([int]$typeFacts.keydown - $keydownBefore) -Suffix ' while the keyboard took the keys') }
    Assert-M2 -Step 'typed' -FrontBefore $frontBefore -PageBefore $pageBefore
    Save-Evidence -Stage 'osk-typed' -Window $window

    # 4. M4 and the cursor (ticket 8.6, AD-8, AD-9): the clip, the focus under the cursor, the click, the DPI space.
    Enter-Step -Id '4' -Title 'cursor over the panel (M4, ticket 8.6)'
    $activatedBefore = Get-Count -App $app -Msg 'oskWindowActivated'
    $actionsBefore = Get-Count -App $app -Msg 'oskActionApplied'
    $foregroundBefore = Get-Foreground

    # The DPI space (AD-8, "Przestrzeń współrzędnych"): the product is PerMonitorV2 through its manifest, so GetProcessDpiAwareness expects per-monitor (2); the
    # rectangle of the window, the clip and the cursor are all read in the per-monitor context, where they are physical pixels like the `pt` of the mouse hook.
    $awareness = -1
    $awarenessResult = $native::GetProcessDpiAwareness($app.Handle, [ref]$awareness)
    $awarenessName = switch ($awareness) { 0 { 'unaware' } 1 { 'system' } 2 { 'per-monitor' } default { 'unknown' } }
    Note "DPI awareness of the product: $awarenessName (HRESULT $awarenessResult)"
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-dpi-awareness'; processAwareness = $awareness; name = $awarenessName; hresult = $awarenessResult })
    if ($awarenessResult -ne 0) { Problem "cursor: GetProcessDpiAwareness failed with $awarenessResult" }

    # 4.0 The cursor enters the window (ticket 8.23, AD-8, "Kursor stoi tam, gdzie go zostawiono"): the clip engages only when the cursor is inside the window drawn in
    # by the corner inset, and the product moves nothing. First the cursor stands on the left edge of the window rectangle at mid height, in the strip the inset
    # leaves between the rectangle and the clip: that is the side of the rounded window, so the clip does not engage and nothing moves the cursor (`cursor-band`:
    # drift 0). Then an injected absolute move to the middle of the window engages it in the same event, again without a move (`cursor-engage`: drift 0 and a clip
    # drawn in by 1..max px). The strip is empty for a window without a measurable region (inset 0), where the left edge is inside the clip: then the band is not a
    # problem, but `cursor-engage` asks for the inset of 1..max px of the plan (AC2) and reports that window as a problem to look at.
    $panel = Invoke-PerMonitor { Get-PanelPoints }
    $rect = $panel.rect
    $bandMaxInset = Get-MaxClipInset -PanelWidth $panel.width
    Move-CursorTo -X $rect.Left -Y ($rect.Top + [int]($panel.height * 0.5))
    Start-Sleep -Milliseconds 400
    $bandFirst = Get-CursorPhysical
    Start-Sleep -Milliseconds 300
    $bandEngagement = Get-ClipEngagement -Rect $rect -MaxInset $bandMaxInset
    [void](Assert-CursorStill -Stage 'cursor-band' -Before $bandFirst -Extra @{ engaged = $bandEngagement.engaged; window = @($rect.Left, $rect.Top, $rect.Right, $rect.Bottom) })
    Move-CursorTo -X ($rect.Left + [int]($panel.width * 0.5)) -Y ($rect.Top + [int]($panel.height * 0.5))
    Start-Sleep -Milliseconds 400
    $engageFirst = Get-CursorPhysical
    Start-Sleep -Milliseconds 300
    $engagement = Get-ClipEngagement -Rect $rect -MaxInset $bandMaxInset
    [void](Assert-CursorStill -Stage 'cursor-engage' -Before $engageFirst -Extra @{ engaged = $engagement.engaged; insetOneToMax = $engagement.inset1 })
    if (-not $engagement.inset1) { Problem "cursor-engage: with the cursor in the middle of the window GetClipCursor is $($engagement.clip.Left),$($engagement.clip.Top),$($engagement.clip.Right),$($engagement.clip.Bottom), not the window drawn in by 1..$bandMaxInset px: the clip did not engage" }
    if ($engagement.inset1 -and $bandEngagement.engaged) { Problem 'cursor-band: the clip engaged with the cursor on the left edge of the window rectangle, in the strip the corner inset leaves out of the clip' }
    # Ticket 11.17 (DW-298): the band was measured where the cursor really stood, not where the move was meant to put it (a clamped or taken move would be a false green).
    if ($engagement.inset1) {
        $bandInBand = Test-InInsetBand -Point $bandFirst -Rect $rect -Clip $engagement.clip
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-band-position'; at = @($bandFirst.X, $bandFirst.Y); inBand = $bandInBand; window = @($rect.Left, $rect.Top, $rect.Right, $rect.Bottom); clip = @($engagement.clip.Left, $engagement.clip.Top, $engagement.clip.Right, $engagement.clip.Bottom) })
        if (-not $bandInBand) { Problem "cursor-band: the cursor stood at $($bandFirst.X),$($bandFirst.Y), not in the inset band of the window ($($rect.Left) to $($engagement.clip.Left) px across, $($rect.Top) to $($rect.Bottom) down), so the band was not measured" }
    }

    # 4.1 The clip is the rectangle of the window drawn in by one corner inset on all four sides (the cursor entered the window in 4.0, so the clip engaged). Ticket 8.22
    # (AD-8, "Narozniki", DW-288): the rectangle reaches the corners that the rounded region leaves out, where the cursor is
    # over the page underneath and a thumbnail under the window would start its hover preview; the inset is the smallest that puts the corner pixels of the
    # clip in the region, so at most the radius in px (22 of the 1696 of the panel).
    $clip = Get-SystemClip
    $clipRect = $clip
    $maxInset = Get-MaxClipInset -PanelWidth $panel.width
    $clipFit = Test-ClipInsetOfWindow -Clip $clip -Rect $rect -MaxInset $maxInset -MinInset 1
    $insets = $clipFit.insets
    $inset = $clipFit.inset
    $insetSame = $clipFit.same
    $insetOk = $clipFit.onWindow
    $clipCornerPixels = @(@($clip.Left, $clip.Top), @(($clip.Right - 1), $clip.Top), @($clip.Left, ($clip.Bottom - 1)), @(($clip.Right - 1), ($clip.Bottom - 1)))
    $cornersOnKeyboard = (@($clipCornerPixels | Where-Object { (Get-RootWindowAt -X $_[0] -Y $_[1]) -ne $oskWindow }).Count -eq 0)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-clip'; window = @($rect.Left, $rect.Top, $rect.Right, $rect.Bottom); clip = @($clip.Left, $clip.Top, $clip.Right, $clip.Bottom); inset = $inset; insets = $insets; maxInset = $maxInset; insetOk = $insetOk; cornersOnKeyboard = $cornersOnKeyboard })
    Note "clip inset $inset px (all four sides equal: $insetSame, at most $maxInset), corner pixels of the clip on the keyboard window: $cornersOnKeyboard"
    if (-not $insetOk) { Problem "cursor: GetClipCursor is $($clip.Left),$($clip.Top),$($clip.Right),$($clip.Bottom), the window is $($rect.Left),$($rect.Top),$($rect.Right),$($rect.Bottom): not one inset of 1..$maxInset px on all four sides" }
    if (-not $cornersOnKeyboard) { Problem 'cursor: a corner pixel of the clip has a window other than the keyboard window under it (the cursor there is over the page)' }

    # 4.2 The cursor pushed out of the window in four directions stops on the edge of the window (relative moves, as a gyroscope sends them).
    # Each measurement reads the cursor twice, 80 ms apart, with the check idle, and repeats up to 3 times (ticket 8.19, DW-267): a fixed offset at rest is
    # a coordinate-space mismatch (the product's problem), a cursor that never rests was moved by another input source (a problem of the run, not a verdict).
    $centerMeasure = Measure-CenterLanding -X ($rect.Left + [int]($panel.width * 0.5)) -Y ($rect.Top + [int]($panel.height * 0.5))
    $centerLanding = $centerMeasure.landing
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-center'; verdict = $centerLanding.verdict; off = $centerLanding.off; maxDrift = $centerLanding.maxDrift; attempts = @($centerMeasure.attempts | ForEach-Object { [ordered]@{ offX = $_.offX; offY = $_.offY; off = $_.off; drift = $_.drift } }) })
    Note "absolute move to the center lands $($centerLanding.off) px away ($($centerLanding.verdict), $(@($centerMeasure.attempts).Count) attempt(s): $(Format-LandingAttempts $centerMeasure.attempts))"
    if ($centerLanding.verdict -eq 'mismatch') { Problem "cursor: an absolute move to the center of the window landed $($centerLanding.off) px away; the injected coordinates and GetCursorPos disagree" }
    elseif ($centerLanding.verdict -eq 'moving') { Problem "cursor: another input source moved the cursor during the absolute move to the center (largest move $($centerLanding.maxDrift) px between two reads 80 ms apart, $(@($centerMeasure.attempts).Count) attempts); keep the remote and the mouse at rest" }
    $edges = @(
        @{ name = 'right'; dx = 4000; dy = 0 },
        @{ name = 'left'; dx = -4000; dy = 0 },
        @{ name = 'down'; dx = 0; dy = 3000 },
        @{ name = 'up'; dx = 0; dy = -3000 })
    foreach ($edge in $edges) {
        $edgeMeasure = Measure-EdgeLanding -Edge $edge -Rect $clipRect
        $landing = $edgeMeasure.landing
        $at = $edgeMeasure.at
        $inside = $edgeMeasure.inside
        $gap = $landing.off
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "cursor-edge-$($edge.name)"; inside = $inside; edgeGapPx = $gap; verdict = $edgeMeasure.verdict; maxDrift = $landing.maxDrift; attempts = @($edgeMeasure.attempts | ForEach-Object { [ordered]@{ off = $_.off; drift = $_.drift } }) })
        Note ("pushed {0}: inside {1}, {2} px from the edge ({3}, {4} attempt(s): {5})" -f $edge.name, $inside, $gap, $edgeMeasure.verdict, @($edgeMeasure.attempts).Count, (Format-LandingAttempts $edgeMeasure.attempts))
        if (-not $inside) { Problem "cursor: pushed $($edge.name) the cursor is at $($at.X),$($at.Y), outside the clip $($clipRect.Left),$($clipRect.Top),$($clipRect.Right),$($clipRect.Bottom)" }
        elseif ($landing.verdict -eq 'mismatch') { Problem "cursor: pushed $($edge.name) the cursor stopped $gap px from the edge of the clip (DPI spaces of the window and the clip differ?)" }
        elseif ($landing.verdict -eq 'moving') { Problem "cursor: another input source moved the cursor while it was pushed $($edge.name) (largest move $($landing.maxDrift) px between two reads 80 ms apart, $(@($edgeMeasure.attempts).Count) attempts); keep the remote and the mouse at rest" }
    }

    # 4.3 The focus follows a real move: the first message after the show only set the base, so the move to another key must change the focus.
    # Where the keys are: the layout of the panel is fixed in stage units (row 1 centered at 64 of 332, `p` 630 right of the center; row 3 at 200, "Usun" 490 right).
    $pAt = @{ x = $rect.Left + [int]($panel.width * (0.5 + 630 / 1696)); y = $rect.Top + [int]($panel.height * (64 / 332)) }
    $usunAt = @{ x = $rect.Left + [int]($panel.width * (0.5 + 490 / 1696)); y = $rect.Top + [int]($panel.height * (200 / 332)) }
    Move-CursorTo -X ($rect.Left + [int]($panel.width * 0.2)) -Y $pAt.y
    Start-Sleep -Milliseconds 250
    # Counted after the preparatory move, which is over a key too: only the move over `p` may satisfy the wait below.
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    Move-CursorTo -X $pAt.x -Y $pAt.y
    if (-not (Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'oskPointerApplied') -gt $pointerBefore })) { Problem 'cursor: no oskPointerApplied within 3 s of a move over a key' }
    $moves = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore)
    if ($moves.Count -gt 0) {
        $lastMove = $moves[-1]
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-hover'; entries = $moves.Count; event = [string]$lastMove.data.event; focusChanged = $lastMove.data.focusChanged; typed = $lastMove.data.typed })
        if ($lastMove.data.focusChanged -ne $true -or $lastMove.data.typed -ne $false) { Problem 'cursor: a move over a key did not move the focus without typing' }
    }
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor: the field changed under a move of the cursor' }
    Save-Evidence -Stage 'osk-cursor-hover' -Window $window

    # 4.4 The click: the press alone types nothing, the release on the same key types it; then "Usun" deletes it with a click, so the field is the marker again.
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor: the press alone changed the field' }
    $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
    if (-not (Wait-For -Seconds 3 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore | Where-Object { $_.data.typed -eq $true }).Count -ge 1 })) { Problem 'cursor: the release on a key did not type it' }
    Assert-Field -Expected ($Marker + 'p') -Step 'cursor-click'
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    Move-CursorTo -X $usunAt.x -Y $usunAt.y
    Start-Sleep -Milliseconds 250
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
    if (-not (Wait-For -Seconds 3 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore | Where-Object { $_.data.deleted -eq $true }).Count -ge 1 })) { Problem 'cursor: a click on "Usun" did not delete' }
    Assert-Field -Expected $Marker -Step 'cursor-delete'

    # 4.5 A click really outside the window, with the clip lifted by "another process", is swallowed by the click gate (the window rectangle, with or without the clip,
    # ticket 8.23) and the clip does not come back while the cursor stands outside; it engages again when the cursor returns into the window (`clip-reengage`).
    # The point is just
    # above the panel, where the page of a search with no match has nothing to click; a click that got through would blur the field.
    $aboveAt = @{ x = $rect.Left + [int]($panel.width * 0.5); y = $rect.Top - 20 }
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    Invoke-PerMonitor { [void]$native::ClipCursor([IntPtr]::Zero); [void]$native::SetCursorPos($aboveAt.x, $aboveAt.y) }
    Start-Sleep -Milliseconds 200
    $liftedClip = Get-SystemClip
    $lifted = ($liftedClip.Right - $liftedClip.Left) -gt ($rect.Right - $rect.Left)
    Note "clip lifted by the check: $lifted"
    $aboveBefore = Get-CursorPhysical
    $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 600
    $afterOutside = Get-OskPageState
    $aboveAfter = Get-CursorPhysical
    $clipBack = Get-SystemClip
    # Ticket 8.23: the clip does not come back while the cursor stands outside the window; the click gate (the window rectangle) swallowed the click anyway.
    $clipBackOutside = ($clipBack.Left -eq $clipRect.Left -and $clipBack.Top -eq $clipRect.Top -and $clipBack.Right -eq $clipRect.Right -and $clipBack.Bottom -eq $clipRect.Bottom)
    [void](Assert-CursorStill -Stage 'cursor-still-click-outside' -Before $aboveBefore -After $aboveAfter)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-click-outside'; clipLifted = $lifted; fieldStillFocused = $afterOutside.activeIsField; clipBackOutside = $clipBackOutside; pageClicks = 0; pointerEntries = ((Get-Count -App $app -Msg 'oskPointerApplied') - $pointerBefore) })
    if (-not $lifted) { Problem 'cursor: the check could not lift the clip, so a click outside the window was not tested' }
    if ($afterOutside.activeIsField -ne $true) { Problem 'cursor: a click outside the window reached the page and blurred the field (it was not swallowed)' }
    if ($clipBackOutside) { Problem 'cursor: the clip came back with the cursor still outside the window (it engages only with the cursor inside)' }
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor: the field changed under a click outside the window' }
    # The cursor comes back into the window: the clip engages again in the event of that move.
    Move-CursorTo -X ($rect.Left + [int]($panel.width * 0.5)) -Y ($rect.Top + [int]($panel.height * 0.5))
    Start-Sleep -Milliseconds 500
    $clipAgain = Get-SystemClip
    $clipRestored = ($clipAgain.Left -eq $clipRect.Left -and $clipAgain.Top -eq $clipRect.Top -and $clipAgain.Right -eq $clipRect.Right -and $clipAgain.Bottom -eq $clipRect.Bottom)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'clip-reengage'; clipRestored = $clipRestored; clip = @($clipAgain.Left, $clipAgain.Top, $clipAgain.Right, $clipAgain.Bottom) })
    if (-not $clipRestored) { Problem 'cursor: the clip did not engage again when the cursor came back into the window' }
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor: the field changed under a click outside the window' }

    # 4.6 The cursor and a click in each corner of the clip (tickets 8.18 and 8.22, AD-8, "Narozniki"). Since 8.22 the clip is drawn in, so its corner pixel is
    # in the rounded region: the keyboard window is under the cursor there (`onKeyboard`) and the page sees no move (`pageMoves`, counted from the first push to
    # the end of the four corners, after the clip came back in 4.5). The click rule of 8.18 is now the net for a cursor that is not held by the clip: the
    # swallow of a click outside the rectangle is measured live in 4.5 (the clip lifted), the swallow of a click at a rectangle corner outside the region only
    # by the unit tests on the real window (OskWindowCornerClickTests), because live the first event puts the clip back and draws the cursor in before a click
    # could land there. The click here lands on the margin of the panel, which has no key (the clip corner is the inset, at most the radius, from the window
    # corner and the margin is 36 DIP), so the page still sees no pointer event, and the keyboard, the field, its focus and its text must be as before.
    [void](Install-ClickRecorder)
    $cornerMovesBase = Install-MouseRecorder
    $corners = @(
        @{ name = 'up-right'; dx = 4000; dy = -3000 },
        @{ name = 'up-left'; dx = -4000; dy = -3000 },
        @{ name = 'down-left'; dx = -4000; dy = 3000 },
        @{ name = 'down-right'; dx = 4000; dy = 3000 })
    $cornersSkipped = $false
    $closedBefore = Get-Count -App $app -Msg 'oskClosed'
    foreach ($corner in $corners) {
        if ($cornersSkipped) { Note "cursor: the $($corner.name) corner was not clicked, the keyboard is closed"; continue }
        $cursorCorner = Move-CursorIntoCorner -Corner $corner -Rect $clipRect
        if (-not $cursorCorner.reached) {
            # A click anywhere else could type a key or move the focus and would spoil the corners after it: no click, no verdict for this corner.
            Problem "cursor: pushed $($corner.name) the cursor is at $($cursorCorner.at.X),$($cursorCorner.at.Y), not in the corner of the window ($($cursorCorner.targetX),$($cursorCorner.targetY)); the corner was not clicked"
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "cursor-corner-$($corner.name)"; at = @($cursorCorner.at.X, $cursorCorner.at.Y); reached = $false; clicked = $false })
            continue
        }
        $cornerRoot = Get-RootWindowAt -X $cursorCorner.at.X -Y $cursorCorner.at.Y
        $onKeyboard = ($cornerRoot -eq $oskWindow)
        $pageMoves = (Get-MouseSeen).n - $cornerMovesBase
        $clicksBefore = Get-ClickCount
        $focusLostBefore = Get-FocusLostCount
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
        $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 60
        $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 600
        $cornerState = Get-OskState
        $pageState = Get-OskPageState
        $pageClicks = (Get-ClickCount) - $clicksBefore
        $focusLost = (Get-FocusLostCount) - $focusLostBefore
        $closed = (Get-Count -App $app -Msg 'oskClosed') - $closedBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "cursor-corner-$($corner.name)"; at = @($cursorCorner.at.X, $cursorCorner.at.Y); reached = $cursorCorner.reached; onKeyboard = $onKeyboard; pageMoves = $pageMoves; pageClicks = $pageClicks; focusLost = $focusLost; closed = $closed; open = $cornerState.open; fieldStillFocused = $pageState.activeIsField; pointerEntries = ((Get-Count -App $app -Msg 'oskPointerApplied') - $pointerBefore) })
        Note ("click in the {0} corner at {1},{2}: on the keyboard {3}, page moves {4}, page events {5}, field ended {6}, keyboard closed {7}, open {8}" -f $corner.name, $cursorCorner.at.X, $cursorCorner.at.Y, $onKeyboard, $pageMoves, $pageClicks, $focusLost, $closed, $cornerState.open)
        # A swallowed click reaches no window, so the keyboard applies nothing for it either (a corner inside the region again would hit the panel).
        $cornerApplied = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore | Where-Object { $_.data.typed -eq $true -or $_.data.deleted -eq $true -or $null -ne $_.data.close })
        # Ticket 11.17 (DW-275): the decision is Get-CornerClickProblems, a pure function with a red fixture of its own (a click that reached the page).
        $cornerVerdict = Get-CornerClickProblems -Record ([pscustomobject]@{ name = $corner.name; atX = $cursorCorner.at.X; atY = $cursorCorner.at.Y; onKeyboard = $onKeyboard; movesBase = $cornerMovesBase; pageMoves = $pageMoves; clicksBefore = $clicksBefore; pageClicks = $pageClicks; closed = $closed; open = $cornerState.open; focusLost = $focusLost; fieldFocused = $pageState.activeIsField; fieldIsMarker = (Test-QueryIs -Expected $Marker); applied = $cornerApplied.Count })
        foreach ($cornerProblem in $cornerVerdict.problems) { Problem $cornerProblem }
        if ($cornerVerdict.keyboardClosed) { $cornersSkipped = $true }
    }
    if (-not $cornersSkipped) {
        # A close that comes later than the 600 ms of the last corner is still a corner's doing.
        Start-Sleep -Milliseconds 1000
        if ((Get-Count -App $app -Msg 'oskClosed') -gt $closedBefore -or -not (Get-OskState).open) { Problem 'cursor: the keyboard closed after the corner clicks' }
    }
    Save-Evidence -Stage 'osk-cursor-corners' -Window $window

    # 4.7 The button held past the long-press threshold (ticket 8.16, AD-8 "Przytrzymanie w osk", DW-241, DW-242, DW-264). The panel measures the hold with the
    # thresholds of input.json (`timing.longPressMs`, `timing.repeatIntervalMs`), so the holds here use the same two numbers. Every record is lengths and counts,
    # never the text. The keyboard produces no Action for the mouse, so the `oskActionApplied` count of this step stays as it was.
    # Where the keys are (the layout is fixed in stage units like `p` and "Usun" above): row 2 at 132 of 332 with `a` 560 left of the center, row 4 at 268 with
    # "Gotowe" 564 right of it.
    $aAt = @{ x = $rect.Left + [int]($panel.width * (0.5 - 560 / 1696)); y = $rect.Top + [int]($panel.height * (132 / 332)) }
    $doneAt = @{ x = $rect.Left + [int]($panel.width * (0.5 + 564 / 1696)); y = $rect.Top + [int]($panel.height * (268 / 332)) }

    # 4.7a A long click on `a` opens the variants row on the threshold, before the release: the focus is on the first variant, the field is as before, and the
    # release is no click (the row stays; one click on `p` closes it without typing).
    Move-CursorTo -X $aAt.x -Y $aAt.y
    Start-Sleep -Milliseconds 250
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    Invoke-MouseHold -HoldMs ($LongPressMs + 300) -WhileHeld { Save-Evidence -Stage 'osk-cursor-long-click' -Window $window }
    Start-Sleep -Milliseconds 400
    $longEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore)
    $holdEntries = @($longEntries | Where-Object { [string]$_.data.event -ceq 'hold' })
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-long-click'; entries = $longEntries.Count; holdEntries = $holdEntries.Count; focusChanged = @($holdEntries | ForEach-Object { $_.data.focusChanged }); typed = @($holdEntries | ForEach-Object { $_.data.typed }); fieldLength = (Get-QueryLength) })
    Note ("long click on a: {0} entries, {1} hold" -f $longEntries.Count, $holdEntries.Count)
    if ($holdEntries.Count -ne 1) { Problem "cursor-long-click: expected one oskPointerApplied with event hold, got $($holdEntries.Count) of $($longEntries.Count)" }
    elseif ($holdEntries[0].data.focusChanged -ne $true -or $holdEntries[0].data.typed -ne $false -or $holdEntries[0].data.deleted -ne $false -or $null -ne $holdEntries[0].data.close) { Problem 'cursor-long-click: the hold did not only move the focus to the first variant' }
    if ($longEntries.Count -ne $holdEntries.Count) { Problem 'cursor-long-click: the release after the hold took a step (it must not be a click)' }
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor-long-click: the field changed, so the base letter was typed' }
    if (-not (Get-OskState).open) { Problem 'cursor-long-click: the keyboard closed' }
    # One click on `p` (outside the row) closes the row without typing.
    Move-CursorTo -X $pAt.x -Y $pAt.y
    Start-Sleep -Milliseconds 250
    Invoke-MouseClick
    Start-Sleep -Milliseconds 400
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'cursor-long-click: a click outside the row typed or changed the field' }

    # 4.7b "Gotowe" held past the threshold does not close the keyboard.
    Move-CursorTo -X $doneAt.x -Y $doneAt.y
    Start-Sleep -Milliseconds 250
    $closedBefore = Get-Count -App $app -Msg 'oskClosed'
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    Invoke-MouseHold -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 800
    $doneEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore)
    $doneClosed = (Get-Count -App $app -Msg 'oskClosed') - $closedBefore
    $doneOpen = (Get-OskState).open
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-hold-done'; oskClosed = $doneClosed; open = $doneOpen; entries = $doneEntries.Count; closeRequested = @($doneEntries | Where-Object { $null -ne $_.data.close }).Count; fieldLength = (Get-QueryLength) })
    Note "Gotowe held: oskClosed $doneClosed, open $doneOpen"
    foreach ($doneProblem in (Get-DoneHoldProblems -Label 'cursor-hold-done' -Closed $doneClosed -Open $doneOpen -Entries $doneEntries -FieldIsMarker (Test-QueryIs -Expected $Marker))) { Problem $doneProblem }

    # 4.7c The button held on "Usun": the click of `p` adds 4 characters, then the hold deletes one on the threshold and one every interval until the release.
    Move-CursorTo -X $pAt.x -Y $pAt.y
    Start-Sleep -Milliseconds 250
    for ($i = 0; $i -lt 4; $i++) { Invoke-MouseClick; Start-Sleep -Milliseconds 200 }
    $padded = $Marker + 'pppp'
    Assert-Field -Expected $padded -Step 'cursor-hold-delete-pad'
    Move-CursorTo -X $usunAt.x -Y $usunAt.y
    Start-Sleep -Milliseconds 250
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    $lengthBefore = Get-QueryLength -EmptyAsZero
    Invoke-MouseHold -HoldMs ($LongPressMs + [int](2.5 * $RepeatIntervalMs))
    Start-Sleep -Milliseconds 1000
    $lengthAfter = Get-QueryLength -EmptyAsZero
    $deleteEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore | Where-Object { $_.data.deleted -eq $true })
    $dropped = $lengthBefore - $lengthAfter
    $isPrefix = Test-QueryIsPrefixOf -Full $padded
    Start-Sleep -Milliseconds 1000
    $lengthLater = Get-QueryLength -EmptyAsZero
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-hold-delete'; lengthBefore = $lengthBefore; lengthAfter = $lengthAfter; dropped = $dropped; deletedEntries = $deleteEntries.Count; holdEntries = @($deleteEntries | Where-Object { [string]$_.data.event -ceq 'hold' }).Count; prefix = $isPrefix; lengthOneSecondLater = $lengthLater })
    Note "mouse held on Usun: the field lost $dropped characters, $($deleteEntries.Count) deletions logged, still a prefix: $isPrefix"
    if ($dropped -lt 2) { Problem "cursor-hold-delete: the field lost $dropped characters, expected at least 2" }
    if ($dropped -gt $MaxHoldDeletions) { Problem "cursor-hold-delete: the field lost $dropped characters, expected at most $MaxHoldDeletions for the hold" }
    if ($dropped -ne $deleteEntries.Count) { Problem "cursor-hold-delete: the field lost $dropped characters but $($deleteEntries.Count) deletions were logged" }
    if (-not $isPrefix) { Problem 'cursor-hold-delete: the field is not a prefix of what was typed' }
    if ($lengthLater -ne $lengthAfter) { Problem "cursor-hold-delete: the field kept losing characters after the release ($lengthAfter, then $lengthLater)" }
    # Back to the marker with clicks on "Usun".
    for ($i = 0; $i -lt 8 -and (Get-QueryLength) -gt $Marker.Length; $i++) { Invoke-MouseClick; Start-Sleep -Milliseconds 300 }
    Assert-Field -Expected $Marker -Step 'cursor-hold-delete-restore'

    # 4.7e The cursor leaves the window in the middle of the series on "Usun" (ticket 11.17, DW-280; ticket 8.16 ends the series at `Leave`): the button is held on
    # "Usun", and while it is held the clip is lifted and the cursor goes just above the window (the pattern of 4.5; with the clip the way out is only through the
    # rounded corners). The series stops there: at most one more deletion (a term already due), none after the release outside the window, and the page sees no
    # click. The cursor then comes back, which engages the clip again. The field is padded first, so the series has characters to delete.
    Move-CursorTo -X $pAt.x -Y $pAt.y
    Start-Sleep -Milliseconds 250
    # 16 characters: a guard for the case that the series comes back (DW-339 went on until the cursor returned, about 11 deletions in this step's timing, and a field
    # the series emptied would spoil every step after it); with 16 the marker is still there and the clicks below take the rest off.
    for ($i = 0; $i -lt 16; $i++) { Invoke-MouseClick; Start-Sleep -Milliseconds 200 }
    $padded = $Marker + ('p' * 16)
    Assert-Field -Expected $padded -Step 'cursor-series-exit-pad'
    Move-CursorTo -X $usunAt.x -Y $usunAt.y
    Start-Sleep -Milliseconds 250
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    $lengthBefore = Get-QueryLength -EmptyAsZero
    $seriesClicksBefore = Get-ClickCount
    $seriesMark = @{ atExit = 0; afterExit = 0; left = $false }
    $countDeletes = { @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore | Where-Object { $_.data.deleted -eq $true }).Count }
    Invoke-MouseHold -HoldMs ($LongPressMs + [int](1.5 * $RepeatIntervalMs)) -WhileHeld {
        $seriesMark.atExit = & $countDeletes
        Invoke-PerMonitor { [void]$native::ClipCursor([IntPtr]::Zero); [void]$native::SetCursorPos($aboveAt.x, $aboveAt.y) }
        Start-Sleep -Milliseconds (4 * $RepeatIntervalMs + 100)
        # The cursor read back at the end of the wait outside: a move that was clamped or taken back leaves it on "Usun", and then the series is a plain hold.
        $seriesMark.left = -not (Test-InRect -Point (Get-CursorPhysical) -Rect $rect)
        $seriesMark.afterExit = & $countDeletes
    }
    # Two intervals and a margin are enough to see a deletion that is due after the release; the cursor goes back into the window below, and a move with the button up
    # ends a hold that is still running, so the series cannot run on through the steps after this one.
    Start-Sleep -Milliseconds (2 * $RepeatIntervalMs + 150)
    $seriesLater = & $countDeletes
    $seriesDropped = $lengthBefore - (Get-QueryLength -EmptyAsZero)
    $seriesClicks = (Get-ClickCount) - $seriesClicksBefore
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-series-exit'; deletesAtExit = $seriesMark.atExit; deletesAfterExit = $seriesMark.afterExit; deletesLater = $seriesLater; dropped = $seriesDropped; pageClicks = $seriesClicks; lengthBefore = $lengthBefore })
    Note "series on Usun with the cursor leaving the window: $($seriesMark.atExit) deletions at the exit, $($seriesMark.afterExit) after it, $seriesLater after the release, the field lost $seriesDropped characters, page clicks $seriesClicks"
    if ($seriesClicksBefore -lt 0 -or $seriesClicks -lt 0) { Problem 'cursor-series-exit: the click recorder was not in the page, so the release outside the window was not judged' }
    $seriesFindings = Get-SeriesExitFindings -AtExit $seriesMark.atExit -AfterExit $seriesMark.afterExit -Later $seriesLater -Dropped $seriesDropped -PageClicks $seriesClicks -LengthBefore $lengthBefore -CursorLeft $seriesMark.left
    # DW-339 (fixed by ticket 13.14): the series ends at the exit and does not run on after the release outside; a series that does is a problem.
    Add-SeriesExitFindings -Findings $seriesFindings
    # The padding is 16 characters; a series that took more than that has taken the marker too, and the steps after this one start from a wrong text.
    if ((Get-QueryLength -EmptyAsZero) -lt $Marker.Length) { Problem 'cursor-series-exit: the series deleted the marker too, so the steps after it start from a wrong text' }
    if (-not (Get-OskState).open) { Problem 'cursor-series-exit: the keyboard closed' }
    Move-CursorTo -X ($rect.Left + [int]($panel.width * 0.5)) -Y ($rect.Top + [int]($panel.height * 0.5))
    Start-Sleep -Milliseconds 500
    $seriesClip = Get-SystemClip
    $seriesClipBack = ($seriesClip.Left -eq $clipRect.Left -and $seriesClip.Top -eq $clipRect.Top -and $seriesClip.Right -eq $clipRect.Right -and $seriesClip.Bottom -eq $clipRect.Bottom)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-series-exit-reengage'; clipRestored = $seriesClipBack })
    if (-not $seriesClipBack) { Problem 'cursor-series-exit: the clip did not engage again when the cursor came back into the window' }

    # 4.7f The button held on "Usun" for less than the threshold and longer than one repeat interval is a click: one deletion and no `hold` entry (ticket 11.17,
    # DW-280): swapped thresholds would make it a hold. Two more `p` first: the series of 4.7e may have deleted every padded character down to the marker, and
    # the click must find a character that is not the marker (what is left of the text is the marker and `p` only, so the restore below ends on the marker).
    Move-CursorTo -X $pAt.x -Y $pAt.y
    Start-Sleep -Milliseconds 250
    for ($i = 0; $i -lt 2; $i++) { Invoke-MouseClick; Start-Sleep -Milliseconds 200 }
    Move-CursorTo -X $usunAt.x -Y $usunAt.y
    Start-Sleep -Milliseconds 250
    $pointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
    $lengthBefore = Get-QueryLength -EmptyAsZero
    $shortHoldMs = [int](($RepeatIntervalMs + $LongPressMs) / 2)
    Note "mouse held on Usun for $shortHoldMs ms, below the threshold of $LongPressMs ms"
    Invoke-MouseHold -HoldMs $shortHoldMs
    Start-Sleep -Milliseconds 800
    $shortEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $pointerBefore)
    $shortDeletes = @($shortEntries | Where-Object { $_.data.deleted -eq $true }).Count
    $shortHolds = @($shortEntries | Where-Object { [string]$_.data.event -ceq 'hold' }).Count
    $shortDropped = $lengthBefore - (Get-QueryLength -EmptyAsZero)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'cursor-hold-short'; holdMs = $shortHoldMs; entries = $shortEntries.Count; deletes = $shortDeletes; holds = $shortHolds; dropped = $shortDropped })
    Note "mouse held on Usun below the threshold: $shortDeletes deletions, $shortHolds hold entries, the field lost $shortDropped characters"
    foreach ($shortProblem in (Get-ShortHoldProblems -Deletes $shortDeletes -Holds $shortHolds -Dropped $shortDropped)) { Problem $shortProblem }
    # Back to the marker with clicks on "Usun" (the padding of 4.7e may still be there, up to 16 characters).
    for ($i = 0; $i -lt 30 -and (Get-QueryLength) -gt $Marker.Length; $i++) { Invoke-MouseClick; Start-Sleep -Milliseconds 300 }
    Assert-Field -Expected $Marker -Step 'cursor-hold-short-restore'

    [void]$native::SetCursorPos($windowRect.Left + 2, $windowRect.Top + 2)
    Start-Sleep -Milliseconds 500
    if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $activatedBefore) { Problem 'M4: the keyboard window reported an activation after the pointer moves and clicks' }
    if ((Get-Foreground).hwnd -ne $foregroundBefore.hwnd) { Problem "M4: the foreground changed to $((Get-Foreground).hwnd)" }
    if ((Get-Count -App $app -Msg 'oskActionApplied') -ne $actionsBefore) { Problem 'M4: the pointer produced a keyboard action' }
    if (-not (Test-QueryIs -Expected $Marker)) { Problem 'M4: the typed letters changed under the pointer' }
    Assert-M2 -Step 'pointer' -FrontBefore $frontBefore -PageBefore $pageBefore
    if (-not (Get-OskState).open) { Problem 'M4: the keyboard closed under the pointer' }
    Save-Evidence -Stage 'osk-cursor' -Window $window

    # 4.7d OK held past the threshold on "Gotowe" (ticket 11.17, DW-280; AC 3 of ticket 8.16 says the mouse or OK): the same as the mouse in 4.7b, with the keys of the
    # D-pad. It comes after the M4 checks above because its keys are keyboard Actions, which those checks count. From a known place (up to the first row, left to q)
    # the layout leads to "Gotowe": down x3 is "123" (as in 4b), right x2 is "Spacja" and "Gotowe". The long OK does nothing on it (the release gives no OK press),
    # leaves its one `oskActionApplied` entry with no text, no deletion and no close, and the keyboard stays open.
    [void](Invoke-OskWalk -Keys (@('up') * 3 + @('left') * 10 + @('down') * 3 + @('right') * 2) -Step 'ok-hold-done-walk')
    $okDoneClosedBefore = Get-Count -App $app -Msg 'oskClosed'
    $okDoneActionsBefore = Get-Count -App $app -Msg 'oskActionApplied'
    Note "injected ok held on Gotowe for $($LongPressMs + 300) ms"
    Send-Key -Vk $vks['ok'] -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 800
    $okDoneEntries = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskActionApplied' | Select-Object -Skip $okDoneActionsBefore)
    $okDoneClosed = (Get-Count -App $app -Msg 'oskClosed') - $okDoneClosedBefore
    $okDoneOpen = (Get-OskState).open
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ok-hold-done'; oskClosed = $okDoneClosed; open = $okDoneOpen; entries = $okDoneEntries.Count; closeRequested = @($okDoneEntries | Where-Object { $null -ne $_.data.close }).Count; fieldLength = (Get-QueryLength) })
    Note "OK held on Gotowe: oskClosed $okDoneClosed, open $okDoneOpen, $($okDoneEntries.Count) entries"
    foreach ($okDoneProblem in (Get-DoneHoldProblems -Label 'ok-hold-done' -Closed $okDoneClosed -Open $okDoneOpen -Entries $okDoneEntries -FieldIsMarker (Test-QueryIs -Expected $Marker))) { Problem $okDoneProblem }
    if ($okDoneEntries.Count -lt 1) { Problem 'ok-hold-done: the long OK left no oskActionApplied entry, so it was not measured on a key of the panel' }

    # 4b. The word: a digit through "123", "Usun", "Spacja", a Polish letter with long OK.
    Enter-Step -Id '4b' -Title 'a digit, a space and a Polish letter (123, Usun, Spacja, long OK)'
    # The focus is on q after step 3 and the pointer only hovers, but a known place is the start of every walk: up to the first row, left to q.
    [void](Invoke-OskWalk -Keys (@('up') * 3 + @('left') * 10) -Step 'word-start')
    $word = $Marker
    $activatedBefore = Get-Count -App $app -Msg 'oskWindowActivated'
    $keydownBefore = Get-PageKeydown
    # 1: down x3 is "123", OK switches the layer and types nothing; up x3 is the digit 1.
    $entry = Invoke-OskWalk -Keys (@('down') * 3 + @('ok')) -Step 'word-123'
    if ($null -ne $entry -and ($entry.data.typed -ne $false -or $entry.data.deleted -ne $false -or $entry.data.focusChanged -ne $true)) { Problem 'word-123: OK on "123" typed, deleted or did not move the focus' }
    Assert-Field -Expected $word -Step 'word-123'
    Save-Evidence -Stage 'osk-symbols' -Window $window
    $entry = Invoke-OskWalk -Keys (@('up') * 3 + @('ok')) -Step 'word-digit'
    if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'word-digit: OK on the digit typed nothing' }
    $word += '1'
    Assert-Field -Expected $word -Step 'word-digit'
    # Back to the letters with "abc" (down x3, OK), then z: up, OK. The next part deletes it again.
    [void](Invoke-OskWalk -Keys (@('down') * 3 + @('ok')) -Step 'word-abc')
    $entry = Invoke-OskWalk -Keys @('up', 'ok') -Step 'word-z'
    if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'word-z: OK on z typed nothing' }
    Assert-Field -Expected ($word + 'z') -Step 'word-z'
    # "Usun": right x7, OK deletes the z and types nothing.
    $entry = Invoke-OskWalk -Keys (@('right') * 7 + @('ok')) -Step 'word-delete'
    if ($null -ne $entry -and ($entry.data.deleted -ne $true -or $entry.data.typed -ne $false)) { Problem 'word-delete: OK on "Usun" did not delete, or typed' }
    Assert-Field -Expected $word -Step 'word-delete'
    # "Spacja": down, left, OK.
    $entry = Invoke-OskWalk -Keys @('down', 'left', 'ok') -Step 'word-space'
    if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'word-space: OK on "Spacja" typed nothing' }
    $word += ' '
    Assert-Field -Expected $word -Step 'word-space'
    # The Polish letter: left, up, up to a; long OK opens the variants row and types nothing; OK types the variant and closes the row.
    [void](Invoke-OskWalk -Keys @('left', 'up', 'up') -Step 'word-a')
    $entry = Invoke-OskWalk -Keys @('long-ok') -Step 'word-long'
    if ($null -ne $entry -and ($entry.data.typed -ne $false -or $entry.data.focusChanged -ne $true -or $null -ne $entry.data.close)) { Problem 'word-long: long OK on a typed, asked to close, or did not move the focus to the first variant' }
    Start-Sleep -Milliseconds 400
    if (-not (Test-QueryIs -Expected $word)) { Problem 'word-long: the field changed after the long OK, so the base letter or the variant was typed too early' }
    Save-Evidence -Stage 'osk-variants' -Window $window
    $entry = Invoke-OskWalk -Keys @('ok') -Step 'word-variant'
    if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'word-variant: OK on the variant typed nothing' }
    $word += $PolishA
    Assert-Field -Expected $word -Step 'word-variant'
    if (-not (Get-OskState).open) { Problem 'word: the keyboard closed while the word was typed' }
    if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $activatedBefore) { Problem 'word: the keyboard window reported an activation while the word was typed' }
    # "Usun" is a real Backspace key event in the field (AD-1, CDP Input.dispatchKeyEvent), so the page sees exactly that one keydown and no other.
    $wordFacts = Get-PageFacts
    $wordKeys = @($wordFacts.keys)
    if ([int]$wordFacts.keydown -ne ($keydownBefore + 1) -or $wordKeys.Count -lt 1) { Problem "word: the page saw keydown x$($wordFacts.keydown), expected only the one Backspace of Usun" }
    elseif ($wordKeys[-1].k -cne 'Backspace' -or $wordKeys[-1].f -ne $true) { Problem 'word: the one keydown the page saw is not a Backspace in the field' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'word-keydown'; keydown = $wordFacts.keydown; breakdown = (Get-KeysBreakdown -Keys $wordKeys) })
    Assert-M2 -Step 'word' -FrontBefore $frontBefore -PageBefore $pageBefore
    # The Backspace is accounted for; a fresh recorder keeps it from counting against the silence checks that follow.
    [void](Install-Recorder)
    Save-Evidence -Stage 'osk-word' -Window $window

    # 4c. OK held on "Usun" (ticket 8.16, AD-8 "Przytrzymanie w osk", DW-264): one deletion on the long, one more for every repeat the held key gives until it is
    # released. A fifth character is typed first (OK on `a`, where the focus came back), so the field has at least 4 characters after the marker.
    Enter-Step -Id '4c' -Title 'OK held on Usun deletes in a series (ticket 8.16)'
    $entry = Invoke-OskWalk -Keys @('ok') -Step 'hold-pad'
    if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'hold-pad: OK on the letter typed nothing' }
    $padded = $word + 'a'
    Assert-Field -Expected $padded -Step 'hold-pad'
    # From `a`: down is z (the nearest key of the row below), seven keys to the right is "Usun" (as in the word above).
    [void](Invoke-OskWalk -Keys (@('down') + @('right') * 7) -Step 'hold-to-usun')
    $actionsBeforeHold = Get-Count -App $app -Msg 'oskActionApplied'
    $lengthBefore = Get-QueryLength -EmptyAsZero
    Note "injected ok held on Usun for $($LongPressMs + [int](2.5 * $RepeatIntervalMs)) ms"
    Send-Key -Vk $vks['ok'] -HoldMs ($LongPressMs + [int](2.5 * $RepeatIntervalMs))
    Start-Sleep -Milliseconds 1000
    $lengthAfter = Get-QueryLength -EmptyAsZero
    $okDeletes = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskActionApplied' | Select-Object -Skip $actionsBeforeHold | Where-Object { $_.data.deleted -eq $true })
    $dropped = $lengthBefore - $lengthAfter
    $isPrefix = Test-QueryIsPrefixOf -Full $padded
    Start-Sleep -Milliseconds 1000
    $lengthLater = Get-QueryLength -EmptyAsZero
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'ok-hold-delete'; lengthBefore = $lengthBefore; lengthAfter = $lengthAfter; dropped = $dropped; deletedEntries = $okDeletes.Count; prefix = $isPrefix; lengthOneSecondLater = $lengthLater })
    Note "OK held on Usun: the field lost $dropped characters, $($okDeletes.Count) deletions logged, still a prefix: $isPrefix"
    if ($dropped -lt 2) { Problem "ok-hold-delete: the field lost $dropped characters, expected at least 2" }
    if ($dropped -gt $MaxHoldDeletions) { Problem "ok-hold-delete: the field lost $dropped characters, expected at most $MaxHoldDeletions for the hold" }
    if ($dropped -ne $okDeletes.Count) { Problem "ok-hold-delete: the field lost $dropped characters but $($okDeletes.Count) deletions were logged" }
    if (-not $isPrefix) { Problem 'ok-hold-delete: the field is not a prefix of what was typed' }
    if ($lengthLater -ne $lengthAfter) { Problem "ok-hold-delete: the field kept losing characters after the key-up ($lengthAfter, then $lengthLater)" }
    if (-not (Get-OskState).open) { Problem 'ok-hold-delete: the keyboard closed' }
    # What is left of the text is a prefix of the word, so the later steps may go on; the Backspaces of the hold are accounted for as above.
    $word = $padded.Substring(0, [math]::Min($padded.Length, [math]::Max(0, $lengthAfter)))
    [void](Install-Recorder)
    Save-Evidence -Stage 'osk-ok-hold-delete' -Window $window

    # Ticket 8.8, DW-227: typing and deleting never gave the page a reason to report the end of the field. If one did, the keyboard closed under the
    # keys, and the run is blocked with this measurement instead of the rule being softened.
    $lostWhileTyping = (Get-FocusLostCount) - $focusLostBaseline
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'typing-focus-lost'; textFocusFalse = $lostWhileTyping; stillOpen = (Get-OskState).open })
    Note "textFocus false reported while the keyboard typed and deleted: $lostWhileTyping"
    if ($lostWhileTyping -ne 0) { Problem "typing: the page reported the end of the field $lostWhileTyping times while the keyboard typed or deleted (DW-227 closes the keyboard on it): blocked with this measurement" }

    # 5. Back closes it.
    Enter-Step -Id '5' -Title 'Back closes the keyboard'
    $closedBefore = Get-Count -App $app -Msg 'oskClosed'
    $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
    $backCursorBefore = Get-CursorPhysical
    [void](Press-OskKey -Key 'back' -Step 'back')
    Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step 'back' -DeferShellCheck
    Start-Sleep -Milliseconds 800
    # Ticket 8.23: Back only releases the clip; the cursor stays where it was.
    [void](Assert-CursorStill -Stage 'cursor-still-back' -Before $backCursorBefore)
    $after = Get-OskPageState
    if ($after.activeIsField -eq $true) { Problem 'back: the field still has focus after the keyboard closed' }
    Complete-BackShellCheck
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'osk-closed-back'; activeIsField = $after.activeIsField; ringCount = $after.ringCount })

    # 5b. A field that shows up after the keyboard opened without one (ticket 8.25, AD-8 "Klawiatura bez pola", "Pole, ktore sie pojawi"): on the results after step 5,
    # the field blurred. F2 opens the keyboard without a field; the check focuses the field itself (the page reports textFocus true); the same show gets the target
    # (`oskFieldGained`, no `oskClosed` between), the window shrinks by the hint row, a letter of the panel reaches `?q=`, and Back closes it like a keyboard with a field.
    Enter-Step -Id '5b' -Title 'a field that shows up after the keyboard opened without one (ticket 8.25)'
    $lateState = Get-OskPageState
    if ($lateState.onSearch -ne $true) { $stepsNotApplicable.Add('5b: the page is not on /search after step 5, so a field that shows up after the keyboard opened without one was not measured; the order is covered by dotnet test'); [void]$stepsPartNotApplicable.Add($script:currentStep) }
    else {
        $lateOpenedBefore = Get-Count -App $app -Msg 'oskOpened'
        $lateIgnoredBefore = Get-Count -App $app -Msg 'oskIgnored'
        $lateShownBefore = Get-Count -App $app -Msg 'oskWindowShown'
        # Before F2: the page gives the field the focus inside the delivery of `osk{true}` (DW-299), so `oskFieldGained` follows `oskOpened` within a few ms.
        $lateGainedBefore = Get-Count -App $app -Msg 'oskFieldGained'
        $lateClosedBefore = Get-Count -App $app -Msg 'oskClosed'
        Note 'injected the keyboard button (F2) on the results with the field blurred'
        Send-Key -Vk $vks['keyboard']
        if (-not (Wait-OskOpened -Before $lateOpenedBefore -Step 'late-field')) { throw 'late-field: the keyboard did not open on the keyboard button, so the rest cannot run' }
        $lateEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $lateOpenedBefore)[0]
        if ([string]$lateEntry.data.reason -cne 'keyboard' -or $lateEntry.data.field -ne $false) { Problem "late-field: oskOpened reason $($lateEntry.data.reason), field $($lateEntry.data.field); expected keyboard and false (the field is blurred after Back)" }
        if ((Get-Count -App $app -Msg 'oskIgnored') -ne $lateIgnoredBefore) { Problem 'late-field: the keyboard button was ignored (oskIgnored)' }
        Assert-OskShown -Step 'late-field' -ShownBefore $lateShownBefore
        $latePanelBare = Invoke-PerMonitor { Get-PanelPoints }
        $lateLength = Get-QueryLength -EmptyAsZero
        # Ticket 13.13 (DW-299): the check does not touch the field. The page gives it the focus (`onOskOpened`), so `oskFieldGained` of the same show follows on its own.
        Note 'waiting for the page to give the search field the focus (oskFieldGained)'
        $lateGained = Wait-For -Seconds 3 -Condition { (Get-Count -App $app -Msg 'oskFieldGained') -gt $lateGainedBefore }
        $lateSameShow = $false
        if ($lateGained) {
            $gained = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskFieldGained' | Select-Object -Skip $lateGainedBefore)[0]
            $lateSameShow = ([string]$gained.data.showId -ceq [string]$lateEntry.data.showId)
            if ([string]$gained.data.appId -cne $AppId) { Problem "late-field: oskFieldGained appId $($gained.data.appId), expected $AppId" }
        }
        $lateClosedBetween = ((Get-Count -App $app -Msg 'oskClosed') -ne $lateClosedBefore)
        $lateField = (Invoke-PageEvaluate -Expression $SearchFieldFactsExpression) | ConvertFrom-Json
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'search-field-given'; gained = $lateGained; sameShow = $lateSameShow; closedBetween = $lateClosedBetween; activeIsField = ($lateField.activeIsField -eq $true); caretAtEnd = ($lateField.caretAtEnd -eq $true); length = $lateField.length })
        foreach ($givenProblem in @(Get-SearchFieldGivenProblems -Gained $lateGained -SameShow $lateSameShow -ClosedBetween $lateClosedBetween -ActiveIsField ($lateField.activeIsField -eq $true) -CaretAtEnd ($lateField.caretAtEnd -eq $true))) { Problem $givenProblem }
        if (-not $lateGained) {
            # The rest of the step needs a field with the focus, so it stays measurable: the check gives it, and the problem above stands.
            Note 'the page did not give the field the focus: the check focuses it for the rest of the step'
            [void](Invoke-PageEvaluate -Expression "(()=>{const f=document.querySelector('input[data-uia=`"$FieldUia`"]');if(!f)return false;f.focus();return document.activeElement===f;})()")
            [void](Wait-For -Seconds 4 -Condition { (Get-Count -App $app -Msg 'oskFieldGained') -gt $lateGainedBefore })
        }
        # DW-300 (ticket 11.15): the hint line goes, the strip it stood in stays, so the window does not change its height. A shrink would come within a moment of
        # the target (the panel presents at once), so the height is read after a pause, not at the first sample, which would pass before a late shrink.
        Start-Sleep -Milliseconds 800
        $lateNow = Invoke-PerMonitor { Get-PanelPoints }
        $unchanged = [math]::Abs($latePanelBare.height - $lateNow.height) -le 2
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'late-field-window'; heightBefore = $latePanelBare.height; heightAfter = $lateNow.height; tolerance = 2; unchanged = $unchanged })
        if (-not $unchanged) { Problem "late-field: the window changed its height when the field appeared ($($latePanelBare.height) -> $($lateNow.height) px, expected the same +- 2: the strip of the hint stays)" }
        # The letter goes to the field now: OK on the first key of the panel (the focus is where Open left it).
        $lateEntryKey = Press-OskKey -Key 'ok' -Step 'late-field-letter'
        if ($null -ne $lateEntryKey -and $lateEntryKey.data.typed -ne $true) { Problem 'late-field: OK on the key typed nothing' }
        if (-not (Wait-For -Seconds $TypeSeconds -Condition { (Get-QueryLength -EmptyAsZero) -eq ($lateLength + 1) })) { Problem "late-field: /search?q= did not grow by one character within $TypeSeconds s of the letter" }
        # The results of the new query may still be loading: wait for a card in view, so the ring of the close (J3) has a first result to stand on.
        [void](Wait-For -Seconds 6 -Condition { ((Invoke-PageEvaluate -Expression $FirstResultRingExpression) | ConvertFrom-Json).firstInView -eq $true })
        Start-Sleep -Milliseconds 500
        $lateCloseBefore = Get-Count -App $app -Msg 'oskClosed'
        $lateDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        [void](Press-OskKey -Key 'back' -Step 'late-field-back')
        Wait-OskClosed -ClosedBefore $lateCloseBefore -DeliveredBefore $lateDeliveredBefore -Reason 'back' -Step 'late-field-back'
        Start-Sleep -Milliseconds 800
        # Ticket 13.13 (J3): a keyboard that opened without a field and got one closes like a keyboard with a field: the ring on the first result, the field blurred.
        $lateAfter = (Invoke-PageEvaluate -Expression $FirstResultRingExpression) | ConvertFrom-Json
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'late-field-back-ring'; ringCount = $lateAfter.ringCount; onFirst = $lateAfter.onFirst; firstInView = $lateAfter.firstInView; ringUia = $lateAfter.ringUia; fieldFocused = $lateAfter.fieldFocused })
        if ($lateAfter.ringCount -ne 1 -or $lateAfter.onFirst -ne $true) { Problem "late-field-back: after Back the ring is not on the first result ($($lateAfter.ringCount) rings, on the first $($lateAfter.onFirst))" }
        if ($lateAfter.fieldFocused -eq $true) { Problem 'late-field-back: the field still has the focus after Back' }
        Save-Evidence -Stage 'osk-late-field' -Window $window
    }

    # 6. M6: Home with the panel open, again and again.
    Enter-Step -Id '6' -Title 'Home with the keyboard open (M6)'
    $homeResults = New-Object System.Collections.Generic.List[object]
    for ($round = 1; $round -le $HomeRounds; $round++) {
        $label = "home-$round"
        # Before the OK, as in step 2: a count taken after oskOpened could still miss this round's entry and point at the previous one.
        $shownBefore = Get-Count -App $app -Msg 'oskWindowShown'
        $homeCursorBefore = Get-CursorPhysical
        $openedBefore = Open-OskByDpad -Step $label
        if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { throw "${label}: the keyboard did not open, so Home is not pressed" }
        Assert-OskShown -Step $label -ShownBefore $shownBefore
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        $changesBefore = Get-Count -App $app -Msg 'appStateChanged'
        Note "injected home, $label"
        Send-Key -Vk $vks['home']
        Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'exit' -Action 'home' -Step $label
        $shellFront = Wait-For -Seconds 6 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() }
        if (-not $shellFront) { Problem "${label}: the shell is not on top within 6 s of Home: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Save-Evidence -Stage "home-$round-shell" -Window $window
        # Ticket 8.23 (DW-289, ticket 8.24): Home with the keyboard open leaves the cursor where it is, so no preview starts under the shell's return.
        [void](Assert-CursorStill -Stage "cursor-still-home-$round" -Before $homeCursorBefore)
        if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesBefore | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem "${label}: no appStateChanged foreground>background" }
        if ($round -eq 1) { Test-ShellKeyboard -Shell $shell -Window $window }
        # The way back is the tile of the shell; the product's WindowManager puts the app on top, the check does not.
        $changesBefore = Get-Count -App $app -Msg 'appStateChanged'
        Start-Sleep -Milliseconds 800
        Note "injected OK on the tile of the shell, $label"
        Send-Key -Vk $vks['ok']
        if (-not (Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesBefore | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 })) { throw "${label}: OK on the tile did not bring Netflix back within 15 s" }
        $edgeFront = Wait-For -Seconds 8 -Condition { Test-FrontIsEdge }
        if (-not $edgeFront) { Problem "${label}: after OK on the tile the foreground is not Edge: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 1000
        $homeResults.Add([ordered]@{ round = $round; shellOnTop = $shellFront; edgeBack = $edgeFront })
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $label; shellOnTop = $shellFront; edgeBack = $edgeFront; windowVisible = (Get-WindowVisible) })
    }

    # 6b. A new document with the keyboard open (ticket 8.8, DW-112 part two, DW-227): osk{active:true} goes to the new document, the keyboard stays open.
    Enter-Step -Id '6b' -Title 'new document with the keyboard open (DW-112)'
    $label = 'reload'
    Open-Address -Path "/search?q=$ProbeLetter" -Step $label
    if (-not (Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 } catch { $false } })) { Stop-NotApplicable "no results of /search within 20 s on $label" }
    Wait-AppFront -Window $window -Step $label
    Start-Sleep -Seconds 3
    if (-not (Get-OskState).open) {
        $openedBefore = Open-OskByDpad -Step $label
        if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { throw "${label}: the keyboard did not open, so the new document is not loaded" }
    }
    else { Note "${label}: the keyboard opened by itself (late autofocus)" }
    Start-Sleep -Milliseconds 800
    $activeBefore = Get-OskPageActiveCount
    $closedBefore = Get-Count -App $app -Msg 'oskClosed'
    $helloBefore = Get-Count -App $app -Msg 'pageHello'
    Open-Address -Path "/search?q=$ProbeLetter" -Step "$label-again"
    $settled = Wait-For -Seconds 15 -Condition { (Get-OskPageActiveCount) -gt $activeBefore -or (Get-Count -App $app -Msg 'oskClosed') -gt $closedBefore }
    $hellos = (Get-Count -App $app -Msg 'pageHello') - $helloBefore
    $closedAfter = Get-Count -App $app -Msg 'oskClosed'
    $closeReason = if ($closedAfter -gt $closedBefore) { [string]@(Get-RunEntries -ProcessId $app.Id -Msg 'oskClosed' | Select-Object -Skip $closedBefore)[0].data.reason } else { '' }
    $activeAfter = Get-OskPageActiveCount
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'reload-open'; settled = $settled; hellos = $hellos; oskActiveDelivered = ($activeAfter - $activeBefore); closedReason = $closeReason; windowVisible = (Get-WindowVisible) })
    if ($closedAfter -gt $closedBefore) {
        # The `false` of the old document got through before `pagehide` (AD-8, "Utrata pola"): a safe direction, not a failure, but the resend was not measured.
        Note "${label}: the keyboard closed with reason '$closeReason' on the new document (the check expects a second osk{active:true} instead when the reason is not textFocusLost)"
        if ($closeReason -cne 'textFocusLost') { Problem "${label}: the keyboard closed with reason '$closeReason' on a new document" }
        else { $stepsNotApplicable.Add("6b: a false of the old document closed the keyboard with textFocusLost before the new one, so the second osk{active:true} was not measured"); [void]$stepsPartNotApplicable.Add($script:currentStep) }
    }
    else {
        if ($activeAfter -le $activeBefore) { Problem "${label}: no second pageOskDelivered {active: true} within 15 s of the new document" }
        if (-not (Get-OskState).open) { Problem "${label}: the keyboard is not open after the new document" }
        if (-not (Get-WindowVisible)) { Problem "${label}: the keyboard window is not visible after the new document" }
        # The page learned about the open keyboard: when its field has the focus again (the late autofocus of /search), it is input-active with no ring.
        [void](Wait-For -Seconds 6 -Condition { (Get-State).activeIsField -eq $true })
        $reloaded = Get-OskPageState
        $forced = $false
        if ($reloaded.activeIsField -ne $true) {
            # The late autofocus of Netflix did not come (AD-6), so the keyboard is open over a page without a field (accepted, AD-8). The check puts the focus
            # in the field itself, as the autofocus would, to show that the new document knows the keyboard is open: the field turns input-active with no ring.
            $forced = $true
            Note "${label}: the new document has no field with the focus; the check focuses it to measure input-active"
            [void](Invoke-PageEvaluate -Expression "(()=>{const f=document.querySelector('input[data-uia=`"navigation+actions+search+input`"]');if(!f)return false;f.focus();return document.activeElement===f;})()")
            [void](Wait-For -Seconds 3 -Condition { (Get-State).activeIsField -eq $true })
            Start-Sleep -Milliseconds 400
            $reloaded = Get-OskPageState
        }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'reload-field'; activeIsField = $reloaded.activeIsField; ringCount = $reloaded.ringCount; hasStyle = ($null -ne $reloaded.style); focusedByCheck = $forced; stillOpen = (Get-OskState).open })
        if ($reloaded.activeIsField -ne $true) { Problem "${label}: the field of the new document has no focus, so input-active could not be measured" }
        else {
            if ($reloaded.ringCount -ne 0) { Problem "${label}: $($reloaded.ringCount) rings with the keyboard open on the new document" }
            if ($null -eq $reloaded.style) { Problem "${label}: the field has the focus on the new document but no input-active style to read" }
            elseif ($reloaded.style.caret -cne $InputActiveCaret -or $reloaded.style.shadow -cne $InputActiveShadow) { Problem "${label}: the field on the new document is not input-active (caret $($reloaded.style.caret), shadow $($reloaded.style.shadow))" }
            if (-not (Get-OskState).open) { Problem "${label}: the keyboard closed when the field of the new document took the focus" }
        }
        Save-Evidence -Stage 'osk-reloaded' -Window $window
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        [void](Press-OskKey -Key 'back' -Step "$label-back")
        Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-back"
    }

    # 6c. A foreign window on top with the keyboard open (ticket 8.8, AD-7, AD-15): losing the window's activation is no fact about the field.
    Enter-Step -Id '6c' -Title 'a foreign window on top with the keyboard open (AD-7)'
    $label = 'foreign'
    Open-Address -Path "/search?q=$ProbeLetter" -Step $label
    if (-not (Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 } catch { $false } })) { Stop-NotApplicable "no results of /search within 20 s on $label" }
    Wait-AppFront -Window $window -Step $label
    Start-Sleep -Seconds 3
    if (-not (Get-OskState).open) {
        $openedBefore = Open-OskByDpad -Step $label
        if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { throw "${label}: the keyboard did not open, so no foreign window is put on top" }
    }
    else { Note "${label}: the keyboard opened by itself (late autofocus)" }
    Start-Sleep -Milliseconds 800
    $beforeForeign = Get-OskPageState
    if ($beforeForeign.activeIsField -ne $true) { Problem "${label}: the field has no focus before the foreign window, so there is nothing to lose" }
    $foreignPanel = Invoke-PerMonitor { Get-PanelPoints }
    $foreignRect = $foreignPanel.rect
    # The clip of the app is the window rectangle drawn in by the corner inset (ticket 8.22), so "the clip is on the keyboard window" is asked of
    # Test-ClipInsetOfWindow, never by comparing GetClipCursor with the window rectangle (DW-243).
    $foreignMaxInset = Get-MaxClipInset -PanelWidth $foreignPanel.width
    # Ticket 8.23: the clip engages only with the cursor inside the window, so the cursor goes to the middle of it first (the move is the check's, and the same
    # injected move that the gyroscope makes), and the clip is the one the foreign window then releases.
    Move-CursorTo -X ($foreignRect.Left + [int](($foreignRect.Right - $foreignRect.Left) / 2)) -Y ($foreignRect.Top + [int](($foreignRect.Bottom - $foreignRect.Top) / 2))
    Start-Sleep -Milliseconds 400
    # Ticket 8.9 (DW-110): what Chromium fires at the loss and the return of the window's activation, with the keyboard open.
    $focusEventsForeign = Install-FocusRecorder
    $closedBefore = Get-Count -App $app -Msg 'oskClosed'
    $lostBefore = Get-FocusLostCount
    $handledBefore = Get-Count -App $app -Msg 'pageTextFocusHandled'
    # The desktop window is no window of the product and no managed one: the foreground is foreign (AD-15).
    [void]$native::SetForegroundWindow($native::GetShellWindow())
    $foreign = Wait-For -Seconds 4 -Condition { (Get-Foreground).hwnd -ne $window.ToInt64() }
    if (-not $foreign) {
        # The foreground stayed with Edge, so the run goes on to steps 7 and 8; the verdict says that 6c was not measured.
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window'; foreignOnTop = $false })
        Note "${label}: the system refused to put a foreign window on top (foreground lock); step 6c is not applicable, the run goes on"
        $stepsNotApplicable.Add("6c: the system refused to put a foreign window on top (foreground lock), so a foreign window with the keyboard open was not measured")
        [void]$stepsPartNotApplicable.Add($script:currentStep)
        [void]$stepsPartNotApplicable.Add($script:currentStep + ':foreground-refused')
    }
    else {
        Start-Sleep -Milliseconds 2500
        $during = Get-OskPageState
        $handledDuring = (Get-Count -App $app -Msg 'pageTextFocusHandled') - $handledBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window'; foreignOnTop = $true; hasFocus = $during.hasFocus; activeIsField = $during.activeIsField; hasStyle = ($null -ne $during.style); textFocusFacts = $handledDuring; closed = ((Get-Count -App $app -Msg 'oskClosed') - $closedBefore); windowVisible = (Get-WindowVisible) })
        Note ("{0}: foreign window on top: document.hasFocus() {1}, the field is activeElement {2}, textFocus facts {3}" -f $label, $during.hasFocus, $during.activeIsField, $handledDuring)
        if ($during.activeIsField -ne $true) { Problem "${label}: the field is no longer document.activeElement with a foreign window on top" }
        if ((Get-FocusLostCount) -ne $lostBefore) { Problem "${label}: the page reported the end of the field when a foreign window took the activation (AD-7)" }
        if ((Get-Count -App $app -Msg 'oskClosed') -ne $closedBefore) { Problem "${label}: the keyboard closed when a foreign window took the foreground (AD-15)" }
        if (-not (Get-OskState).open) { Problem "${label}: the keyboard is not open with a foreign window on top" }
        # DW-243: the cursor clip is released while a foreign window is on top, and comes back with the app (the gate acts on the next pointer event).
        Move-CursorBy -Dx 2 -Dy 0
        Start-Sleep -Milliseconds 300
        Move-CursorBy -Dx -2 -Dy 0
        Start-Sleep -Milliseconds 400
        $clipForeign = Get-SystemClip
        $clipForeignFit = Test-ClipInsetOfWindow -Clip $clipForeign -Rect $foreignRect -MaxInset $foreignMaxInset
        $clipHeld = $clipForeignFit.onWindow
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window-clip'; window = @($foreignRect.Left, $foreignRect.Top, $foreignRect.Right, $foreignRect.Bottom); clip = @($clipForeign.Left, $clipForeign.Top, $clipForeign.Right, $clipForeign.Bottom); inset = $clipForeignFit.inset; insets = $clipForeignFit.insets; maxInset = $foreignMaxInset; stillConfined = $clipHeld })
        Note "${label}: the clip is still the keyboard window with a foreign window on top: $clipHeld"
        if ($clipHeld) { Problem "${label}: the cursor clip stayed on the keyboard window with a foreign window on top (DW-243)" }
        Set-Front -Handle $window
        if (-not (Wait-For -Seconds 5 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() })) { throw "${label}: the app window did not come back to the foreground: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 1200
        $afterForeign = Get-OskPageState
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window-back'; hasFocus = $afterForeign.hasFocus; activeIsField = $afterForeign.activeIsField; ringCount = $afterForeign.ringCount; open = (Get-OskState).open })
        $foreignEvents = @(Get-FocusEvents -Skip $focusEventsForeign)
        Note ("{0}: focus events of the page over the loss and the return of the activation: [{1}]" -f $label, (Format-FocusEvents -Events $foreignEvents))
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window-focus-events'; events = (Format-FocusEvents -Events $foreignEvents) })
        Move-CursorBy -Dx 2 -Dy 0
        Start-Sleep -Milliseconds 300
        Move-CursorBy -Dx -2 -Dy 0
        Start-Sleep -Milliseconds 400
        $clipBack = Get-SystemClip
        # The clip that comes back is the one drawn in (-MinInset 1): the whole window rectangle would be the clip from before ticket 8.22.
        $clipBackFit = Test-ClipInsetOfWindow -Clip $clipBack -Rect $foreignRect -MaxInset $foreignMaxInset -MinInset 1
        $clipReturned = $clipBackFit.onWindow
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'foreign-window-clip-back'; clip = @($clipBack.Left, $clipBack.Top, $clipBack.Right, $clipBack.Bottom); inset = $clipBackFit.inset; insets = $clipBackFit.insets; maxInset = $foreignMaxInset; confinedAgain = $clipReturned })
        if (-not $clipReturned) { Problem "${label}: the cursor clip did not come back on the keyboard window when the app came back (DW-243)" }
        if (-not (Get-OskState).open) { Problem "${label}: the keyboard closed when the app came back" }
        if ($afterForeign.activeIsField -ne $true) { Problem "${label}: the field lost its focus when the app came back" }
        if ($afterForeign.ringCount -ne 0) { Problem "${label}: $($afterForeign.ringCount) rings with the keyboard open after the app came back" }
        if ($null -eq $afterForeign.style -or $afterForeign.style.caret -cne $InputActiveCaret) { Problem "${label}: the field is not input-active after the app came back" }
    }
    if ((Get-OskState).open) {
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        [void](Press-OskKey -Key 'back' -Step "$label-back")
        Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-back"
    }

    # 6d. A field with the focus outside Foreground (ticket 8.9, DW-110, DW-254; AD-7 "Kierunek DW-110"): Home, the way back by the tile and by a switch from
    # outside, then the keyboard button. The Orchestrator keeps the last fact of the app outside Foreground, the return opens nothing by itself, and `Keyboard`
    # opens the keyboard from the remembered fact. The page repeats nothing when the window gets its activation back, so this is the only way the host knows.
    Enter-Step -Id '6d' -Title 'a field with the focus outside Foreground, the return and the keyboard button (DW-110)'
    $rememberedRounds = 0
    foreach ($round in @(@{ label = 'home-open'; mode = 'tile'; kind = 'open' }, @{ label = 'home-field-tile'; mode = 'tile'; kind = 'field' }, @{ label = 'home-field-foreign'; mode = 'foreign'; kind = 'field' })) {
        $label = $round.label
        Open-Address -Path "/search?q=$ProbeLetter" -Step $label
        if (-not (Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 } catch { $false } })) { Stop-NotApplicable "no results of /search within 20 s on $label" }
        Wait-AppFront -Window $window -Step $label
        Start-Sleep -Seconds 3
        $focusEventsBefore = Install-FocusRecorder
        if ($round.kind -ceq 'open') {
            # Home over an open keyboard: the keyboard closes, `blur()` takes the field down in the window without activation, the late `false` forgets the fact.
            if (-not (Get-OskState).open) {
                $openedBefore = Open-OskByDpad -Step $label
                if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { throw "${label}: the keyboard did not open, so Home is not pressed" }
            }
            Start-Sleep -Milliseconds 800
        }
        elseif ((Get-OskState).open) {
            # The late autofocus of Netflix opened it by itself: Back closes it and takes the field down; the field gets the focus again outside Foreground below.
            $closedBefore = Get-Count -App $app -Msg 'oskClosed'
            $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
            [void](Press-OskKey -Key 'back' -Step "$label-back")
            Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-back"
            Start-Sleep -Milliseconds 800
        }
        $factsBefore = Get-Count -App $app -Msg 'pageTextFocusHandled'
        $openedBefore = Get-Count -App $app -Msg 'oskOpened'
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $ignoredBefore = Get-Count -App $app -Msg 'oskIgnored'
        $changesBefore = Get-Count -App $app -Msg 'appStateChanged'
        $activatedBefore = Get-Count -App $app -Msg 'oskWindowActivated'
        Note "injected home, $label"
        Send-Key -Vk $vks['home']
        if (-not (Wait-For -Seconds 6 -Condition { (Get-Foreground).hwnd -eq $shell.ToInt64() })) { Problem "${label}: the shell is not on top within 6 s of Home: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        if (-not (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesBefore | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'foreground>background' }).Count -ge 1 })) { Problem "${label}: no appStateChanged foreground>background" }
        Start-Sleep -Milliseconds 1500
        if ($round.kind -ceq 'field') {
            # The field gets the focus while the app is in Background (the page is in a window without activation): what Chromium fires for it, and what
            # the page reports, is the measurement.
            $set = Set-FieldFocusInBackground
            Note "${label}: the check focused the field in Background with focus emulation of its own CDP connection: $set"
            if (-not $set) {
                # No emulation: a plain focus() fires nothing until the window is activated (measured), so the fact then comes with the return, if at all.
                $set = Invoke-PageEvaluate -Expression "(()=>{const f=document.querySelector('input[data-uia=`"$FieldUia`"]');if(!f)return false;f.focus();return document.activeElement===f;})()"
                Note "${label}: the check focused the field by a plain focus() in Background: $set"
            }
            Start-Sleep -Milliseconds 1000
        }
        $eventsInBackground = @(Get-FocusEvents -Skip $focusEventsBefore)
        $factsInBackground = @(Get-TextFocusFacts -Skip $factsBefore)
        Note ("{0}: in Background the page fired [{1}] and reported [{2}]" -f $label, (Format-FocusEvents -Events $eventsInBackground), (Format-TextFocusFacts -Facts $factsInBackground))
        $remembered = @($factsInBackground | Where-Object { $_.active -eq $true -and $_.ignored -ne $true }).Count -ge 1
        $forgotten = @($factsInBackground | Where-Object { $_.active -eq $false -and $_.ignored -ne $true }).Count -ge 1
        # The way back. The page gets its activation back by the product's own WindowManager; the check only presses OK on the tile or asks for the window.
        $changesBack = Get-Count -App $app -Msg 'appStateChanged'
        if ($round.mode -ceq 'tile') {
            Note "injected OK on the tile of the shell, $label"
            Send-Key -Vk $vks['ok']
        }
        else {
            Note "the check asks for the app window (a switch from outside), $label"
            Set-Front -Handle $window
        }
        $back = Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesBack | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 }
        if (-not $back) {
            if ($round.mode -ceq 'foreign') {
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $label; returned = $false })
                $stepsNotApplicable.Add("6d ${label}: the app did not come back from Background by a switch from outside within 15 s, so that way back was not measured")
                [void]$stepsPartNotApplicable.Add($script:currentStep)
                Set-Front -Handle $shell
                $changesBack = Get-Count -App $app -Msg 'appStateChanged'
                Send-Key -Vk $vks['ok']
                if (-not (Wait-For -Seconds 15 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'appStateChanged' | Select-Object -Skip $changesBack | Where-Object { $_.data.appId -eq $AppId -and ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -eq 'background>foreground' }).Count -ge 1 })) { throw "${label}: OK on the tile did not bring Netflix back within 15 s" }
            }
            else { throw "${label}: OK on the tile did not bring Netflix back within 15 s" }
        }
        if (-not (Wait-For -Seconds 8 -Condition { Test-FrontIsEdge })) { Problem "${label}: after the return the foreground is not Edge: $((Get-Foreground) | ConvertTo-Json -Compress)" }
        Start-Sleep -Milliseconds 2000
        $eventsAfter = @(Get-FocusEvents -Skip ($focusEventsBefore + $eventsInBackground.Count))
        $factsAfter = @(Get-TextFocusFacts -Skip ($factsBefore + $factsInBackground.Count))
        $openedByReturn = (Get-Count -App $app -Msg 'oskOpened') - $openedBefore
        $pageNow = Get-OskPageState
        Note ("{0}: after the return the page fired [{1}], reported [{2}], the keyboard opened by itself x{3}, hasFocus {4}, the field is activeElement {5}" -f $label, (Format-FocusEvents -Events $eventsAfter), (Format-TextFocusFacts -Facts $factsAfter), $openedByReturn, $pageNow.hasFocus, $pageNow.activeIsField)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $label; mode = $round.mode; kind = $round.kind; eventsInBackground = (Format-FocusEvents -Events $eventsInBackground); factsInBackground = (Format-TextFocusFacts -Facts $factsInBackground); eventsAfterReturn = (Format-FocusEvents -Events $eventsAfter); factsAfterReturn = (Format-TextFocusFacts -Facts $factsAfter); rememberedInBackground = $remembered; forgottenInBackground = $forgotten; keyboardOpenedByReturn = $openedByReturn; hasFocus = $pageNow.hasFocus; activeIsField = $pageNow.activeIsField })
        # What the Keyboard gate must say. A fact `true` that came in Background and no `false` after it is a remembered field: the return opens nothing, the
        # button opens the keyboard. After Home over the open keyboard the late `false` forgot the field: the button opens nothing.
        # A `true` that arrives after the return but opened nothing came while the app was still in Background (the window gets its activation before the
        # state turns Foreground on a switch from outside): it is remembered too, which is the original DW-110 case.
        $lateTrue = @($factsAfter | Where-Object { $_.active -eq $true -and $_.ignored -ne $true }).Count -ge 1
        if (-not $remembered -and $lateTrue -and $openedByReturn -eq 0) { $remembered = $true }
        $expectOpen = $remembered -and -not $forgotten -and -not (@($factsAfter | Where-Object { $_.active -eq $false -and $_.ignored -ne $true }).Count -ge 1)
        if ($round.kind -ceq 'open') { $expectOpen = $false }
        if ($expectOpen) { $rememberedRounds++ }
        if ($expectOpen -and $openedByReturn -ne 0) { Problem "${label}: the return opened the keyboard by itself x$openedByReturn; a fact remembered outside Foreground only sets the Keyboard gate" }
        if (-not $expectOpen -and $round.kind -ceq 'field') {
            # The fact came with the activation in Foreground and opened the keyboard by itself (DW-109), or not at all: this round did not reach a field
            # remembered outside Foreground.
            Note "${label}: no field remembered outside Foreground in this round (the page reported [$(Format-TextFocusFacts -Facts $factsInBackground)] in Background and [$(Format-TextFocusFacts -Facts $factsAfter)] after the return)"
        }
        if ($openedByReturn -gt 0 -and (Get-OskState).open) {
            $closedBefore = Get-Count -App $app -Msg 'oskClosed'
            $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
            [void](Press-OskKey -Key 'back' -Step "$label-back")
            Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-back"
            Start-Sleep -Milliseconds 800
        }
        $openedBeforeKey = Get-Count -App $app -Msg 'oskOpened'
        $ignoredBeforeKey = Get-Count -App $app -Msg 'oskIgnored'
        Note "injected the keyboard button (F2), $label"
        Send-Key -Vk $vks['keyboard']
        if ($expectOpen) {
            if (-not (Wait-For -Seconds 4 -Condition { (Get-Count -App $app -Msg 'oskOpened') -gt $openedBeforeKey })) { Problem "${label}: the keyboard button did not open the keyboard from the remembered field (DW-110)" }
            else {
                $keyEntry = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $openedBeforeKey)[0]
                if ([string]$keyEntry.data.reason -cne 'keyboard') { Problem "${label}: oskOpened reason $($keyEntry.data.reason), expected keyboard" }
                if (-not (Wait-For -Seconds 3 -Condition { (Get-WindowVisible) })) { Problem "${label}: the keyboard window is not visible after the keyboard button" }
                Save-Evidence -Stage "$label-keyboard-opened" -Window $window
                $closedBefore = Get-Count -App $app -Msg 'oskClosed'
                $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
                [void](Press-OskKey -Key 'back' -Step "$label-key-back")
                Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-key-back"
            }
        }
        elseif ($round.kind -ceq 'open') {
            # Ticket 8.25: the field the keyboard took down is forgotten, so the button opens the keyboard without a field (the button was ignored before ticket 8.25).
            $opened = Wait-For -Seconds 4 -Condition { (Get-Count -App $app -Msg 'oskOpened') -gt $openedBeforeKey }
            $keyEntry = if ($opened) { @(Get-RunEntries -ProcessId $app.Id -Msg 'oskOpened' | Select-Object -Skip $openedBeforeKey)[0] } else { $null }
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$label-keyboard-button"; opened = $opened; reason = $(if ($null -ne $keyEntry) { [string]$keyEntry.data.reason } else { '' }); field = $(if ($null -ne $keyEntry) { $keyEntry.data.field } else { $null }); ignored = ((Get-Count -App $app -Msg 'oskIgnored') - $ignoredBeforeKey) })
            if (-not $opened) { Problem "${label}: the keyboard button after Home over the open keyboard did not open the keyboard without a field" }
            else {
                if ([string]$keyEntry.data.reason -cne 'keyboard' -or $keyEntry.data.field -ne $false) { Problem "${label}: oskOpened reason $($keyEntry.data.reason), field $($keyEntry.data.field); expected keyboard and false" }
                if (-not (Wait-For -Seconds 3 -Condition { (Get-WindowVisible) })) { Problem "${label}: the keyboard window is not visible after the keyboard button without a field" }
                Save-Evidence -Stage "$label-keyboard-opened" -Window $window
                $closedBefore = Get-Count -App $app -Msg 'oskClosed'
                $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
                Send-Key -Vk $vks['keyboard']
                Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'keyboard' -Step "$label-key-close"
            }
            if ((Get-Count -App $app -Msg 'oskIgnored') -ne $ignoredBeforeKey) { Problem "${label}: the keyboard button was ignored (oskIgnored)" }
        }
        else {
            Start-Sleep -Milliseconds 1000
            Note "${label}: the keyboard button without a remembered field: oskOpened +$((Get-Count -App $app -Msg 'oskOpened') - $openedBeforeKey), oskIgnored +$((Get-Count -App $app -Msg 'oskIgnored') - $ignoredBeforeKey)"
            # Ticket 8.25: the button always opens the keyboard now; it is never ignored.
            if ((Get-Count -App $app -Msg 'oskIgnored') -ne $ignoredBeforeKey) { Problem "${label}: the keyboard button without a remembered field was ignored (oskIgnored)" }
            if ((Get-Count -App $app -Msg 'oskOpened') -le $openedBeforeKey) { Problem "${label}: the keyboard button without a remembered field opened nothing" }
            if ((Get-OskState).open) {
                $closedBefore = Get-Count -App $app -Msg 'oskClosed'
                $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
                [void](Press-OskKey -Key 'back' -Step "$label-key-back")
                Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step "$label-key-back"
            }
        }
        if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $activatedBefore) { Problem "${label}: the keyboard window reported an activation" }
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'home-field-summary'; roundsWithRememberedField = $rememberedRounds })
    if ($rememberedRounds -eq 0) { $stepsNotApplicable.Add('6d: no round reached a field remembered outside Foreground (no textFocus fact came while the app was in Background), so the keyboard button after the return was not measured; the memory is covered by dotnet test'); [void]$stepsPartNotApplicable.Add($script:currentStep) }

    # 7. Results: "Gotowe" and Back close the keyboard with the ring on the results, and the cursor stays where the user left it (ticket 8.23, AD-8, "Kursor stoi tam,
    # gdzie go zostawiono", R14; before it the host moved the cursor to the corner of the monitor, ticket 8.15): the product never moves it. The page holds the cursor
    # hidden and the hover off with a second constructed sheet (`pointer-events: none` on everything but the root), so a card under the cursor shows no hover and
    # starts no preview, until a trusted move, press or wheel wakes both sheets.
    Enter-Step -Id '7' -Title 'Gotowe and Back with results, the cursor after the close'
    $parkWindowRect = New-Object OskCheck.Native+RECT
    [void]$native::GetWindowRect($window, [ref]$parkWindowRect)
    $parkX = $parkWindowRect.Left + 2
    $parkY = $parkWindowRect.Top + 2
    # The keyboard closed, so its clip does not hold the cursor away from the calibration point.
    if ((Get-OskState).open) {
        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        [void](Press-OskKey -Key 'back' -Step 'cursor-calibration-back')
        Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason 'back' -Step 'cursor-calibration-back'
    }
    $calibration = Get-ClientCalibration -ParkX $parkX -ParkY $parkY
    $activatedBeforeCursorRounds = Get-Count -App $app -Msg 'oskWindowActivated'
    foreach ($closing in @(@{ name = 'done'; keys = @(); reason = 'done' }, @{ name = 'back'; keys = @('back'); reason = 'back' })) {
        $label = "results-$($closing.name)"
        Open-Address -Path "/search?q=$ProbeLetter" -Step $label
        if (-not (Wait-For -Seconds 20 -Condition { try { Confirm-Recorder; $probe = Get-State; $probe.onSearch -eq $true -and $probe.galleryCards -gt 0 } catch { $false } })) { Stop-NotApplicable "no results of /search within 20 s on $label" }
        Wait-AppFront -Window $window -Step $label
        # A late autofocus of Netflix opens the keyboard by itself (AD-6, R1); otherwise the field is reached with the D-pad.
        $roundCursorBefore = Get-CursorPhysical
        Start-Sleep -Seconds 3
        $state = Get-OskState
        if (-not $state.open) {
            $openedBefore = Open-OskByDpad -Step $label
            if (-not (Wait-OskOpened -Before $openedBefore -Step $label)) { throw "${label}: the keyboard did not open" }
        }
        else { Note "${label}: the keyboard opened by itself (late autofocus)" }
        Start-Sleep -Milliseconds 800

        # Where the cursor stands when the keyboard closes. The round of "Gotowe" puts it on the key (the pointer sets the focus, OK presses it); the round of
        # Back puts it over a result card under the keyboard window, away from the rounded corners, which is the place the hover preview starts from.
        $cursorPanel = Invoke-PerMonitor { Get-PanelPoints }
        $oskRect = $cursorPanel.rect
        $oskMaxInset = Get-MaxClipInset -PanelWidth $cursorPanel.width

        # The keyboard opened over a cursor that stood at the control point, outside its window: nothing moved the cursor and the clip did not engage.
        $roundOpenEngagement = Get-ClipEngagement -Rect $oskRect -MaxInset $oskMaxInset
        $roundOpenInside = Test-InRect -Point $roundCursorBefore -Rect $oskRect
        [void](Assert-CursorStill -Stage "cursor-still-open-$($closing.name)" -Before $roundCursorBefore -Extra @{ engaged = $roundOpenEngagement.engaged; cursorInsideWindow = $roundOpenInside })
        if ($roundOpenInside) { Problem "${label}: the cursor stands inside the keyboard window at the open, so the open with the cursor outside was not tested" }
        elseif ($roundOpenEngagement.engaged) { Problem "${label}: the clip engaged at the open with the cursor outside the keyboard window" }
        $cursorTarget = $null
        $cardUnder = $null
        if ($closing.name -eq 'done') {
            $doneAt = @{ x = $oskRect.Left + [int]($cursorPanel.width * (0.5 + 564 / 1696)); y = $oskRect.Top + [int]($cursorPanel.height * (268 / 332)) }
            # The first message of the panel after a show only sets the base: a preparatory move over the row, then the move onto the key changes the focus.
            Move-CursorTo -X ($oskRect.Left + [int]($cursorPanel.width * 0.2)) -Y $doneAt.y
            Start-Sleep -Milliseconds 250
            Move-CursorTo -X $doneAt.x -Y $doneAt.y
            Start-Sleep -Milliseconds 400
            $cursorTarget = [pscustomobject]@{ x = $doneAt.x; y = $doneAt.y }
        }
        elseif ($null -ne $calibration) {
            # Ticket 8.22 (AD-8, "Narozniki", DW-288): the cursor pushed into each corner of the clip of the open keyboard stays over the keyboard window, so the page
            # under the corner of the window rectangle (which the rounded region leaves out) sees no move and starts no hover preview, with a card under that corner
            # or not (`cardUnderCorner` is measured at the corner pixel of the window rectangle, the calibration of this step). The recorder is installed again,
            # because the document of this round is a new one.
            [void](Install-MouseRecorder)
            # The keyboard opened over a cursor outside its window, so the clip is not on yet (AD-8: it engages only with the cursor inside the narrowed rectangle):
            # the cursor goes to the middle of the window, over the keys, and the clip engages with an inset of 1..max before it is pushed into the corners.
            Move-CursorTo -X ($oskRect.Left + [int](($oskRect.Right - $oskRect.Left) / 2)) -Y ($oskRect.Top + [int](($oskRect.Bottom - $oskRect.Top) / 2))
            Start-Sleep -Milliseconds 400
            $cornerEngagement = Get-ClipEngagement -Rect $oskRect -MaxInset $oskMaxInset
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'results-corner-engage'; engaged = $cornerEngagement.engaged; insetOneToMax = $cornerEngagement.inset1 })
            Note ("{0}: the cursor moved into the keyboard window: clip engaged {1}, inset 1..max {2}" -f $label, $cornerEngagement.engaged, $cornerEngagement.inset1)
            if (-not $cornerEngagement.inset1) { Problem "${label}: the clip did not engage after the cursor moved into the keyboard window (GetClipCursor is $($cornerEngagement.clip.Left),$($cornerEngagement.clip.Top),$($cornerEngagement.clip.Right),$($cornerEngagement.clip.Bottom))" }
            $cornerClip = $cornerEngagement.clip
            $cornerMovesBase = (Get-MouseSeen).n
            $cardsUnderCorners = 0
            foreach ($corner in @(@{ name = 'up-right'; dx = 4000; dy = -3000 }, @{ name = 'up-left'; dx = -4000; dy = -3000 }, @{ name = 'down-left'; dx = -4000; dy = 3000 }, @{ name = 'down-right'; dx = 4000; dy = 3000 })) {
                $pushed = Move-CursorIntoCorner -Corner $corner -Rect $cornerClip
                Start-Sleep -Seconds 3
                $cornerAt = Get-CursorPhysical
                $cornerRoot = Get-RootWindowAt -X $cornerAt.X -Y $cornerAt.Y
                $cornerOnKeyboard = ($cornerRoot -eq $oskWindow)
                $cornerPageMoves = (Get-MouseSeen).n - $cornerMovesBase
                $cornerCss = ConvertTo-CssPoint -Calibration $calibration -X $cornerAt.X -Y $cornerAt.Y
                $cornerPreview = (Get-CssPointFacts -X $cornerCss.x -Y $cornerCss.y).previewOpen
                $windowCornerX = if ($corner.dx -gt 0) { $oskRect.Right - 1 } else { $oskRect.Left }
                $windowCornerY = if ($corner.dy -gt 0) { $oskRect.Bottom - 1 } else { $oskRect.Top }
                $windowCornerCss = ConvertTo-CssPoint -Calibration $calibration -X $windowCornerX -Y $windowCornerY
                $cardUnderCorner = (Get-CssPointFacts -X $windowCornerCss.x -Y $windowCornerCss.y).inCard
                if ($cardUnderCorner -eq $true) { $cardsUnderCorners++ }
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "results-corner-$($corner.name)"; at = @($cornerAt.X, $cornerAt.Y); reached = $pushed.reached; onKeyboard = $cornerOnKeyboard; pageMoves = $cornerPageMoves; previewOpen = $cornerPreview; cardUnderCorner = $cardUnderCorner; windowCorner = @($windowCornerX, $windowCornerY) })
                Note ("{0}: pushed {1}, cursor {2},{3}: reached {4}, on the keyboard {5}, page moves {6}, preview open {7}, card under the window corner {8}" -f $label, $corner.name, $cornerAt.X, $cornerAt.Y, $pushed.reached, $cornerOnKeyboard, $cornerPageMoves, $cornerPreview, $cardUnderCorner)
                if (-not $pushed.reached) { Problem "${label}: pushed $($corner.name) the cursor is at $($cornerAt.X),$($cornerAt.Y), not in the corner of the clip ($($pushed.targetX),$($pushed.targetY))" }
                if (-not $cornerOnKeyboard) { Problem "${label}: the cursor in the $($corner.name) corner of the clip is not over the keyboard window" }
                if ($cornerMovesBase -lt 0 -or $cornerPageMoves -lt 0) { Problem "${label}: the mousemove recorder was not in the page for the $($corner.name) corner" }
                elseif ($cornerPageMoves -gt 0) { Problem "${label}: the page saw $cornerPageMoves mousemove with the cursor in the corners of the clip (up to the $($corner.name) corner)" }
                if ($cornerPreview -eq $true) { Problem "${label}: a hover preview opened with the cursor in the $($corner.name) corner of the clip" }
            }
            if ($cardsUnderCorners -eq 0) {
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'results-corner-preview-branch'; previewBranchLive = $false })
                Note "${label}: no result card lies under any corner pixel of the keyboard window, so the preview branch was not live here; the count of page moves decides"
            }
            else { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'results-corner-preview-branch'; previewBranchLive = $true; cornersWithCard = $cardsUnderCorners }) }
            $cursorTarget = Find-CardPointUnder -Calibration $calibration -Rect $oskRect
            if ($null -eq $cursorTarget) { Problem "${label}: no result card lies under the keyboard window, so the cursor could not be put over one" }
            else { Move-CursorTo -X $cursorTarget.x -Y $cursorTarget.y; Start-Sleep -Milliseconds 400 }
        }
        $beforeAt = Get-CursorPhysical
        if ($null -ne $calibration -and $null -ne $cursorTarget) {
            $css = ConvertTo-CssPoint -Calibration $calibration -X $cursorTarget.x -Y $cursorTarget.y
            $cardUnder = (Get-CssPointFacts -X $css.x -Y $css.y).inCard
        }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "cursor-before-$($closing.name)"; x = $beforeAt.X; y = $beforeAt.Y; inKeyboard = (Test-InRect -Point $beforeAt -Rect $oskRect); cardUnder = $cardUnder; target = $cursorTarget })
        if (-not (Test-InRect -Point $beforeAt -Rect $oskRect)) { Problem "${label}: the cursor is not inside the keyboard window before the close ($($beforeAt.X),$($beforeAt.Y) in $($oskRect.Left),$($oskRect.Top),$($oskRect.Right),$($oskRect.Bottom))" }

        $closedBefore = Get-Count -App $app -Msg 'oskClosed'
        $deliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        if ($closing.name -eq 'done') { [void](Press-OskKey -Key 'ok' -Step $label) }
        else { foreach ($key in $closing.keys) { [void](Press-OskKey -Key $key -Step $label) } }
        # The shell check after a Back waits until the cursor is measured, so the 2.5 s below still count from the close.
        Wait-OskClosed -ClosedBefore $closedBefore -DeliveredBefore $deliveredBefore -Reason $closing.reason -Step $label -DeferShellCheck
        # Ticket 11.17 (DW-276): for 3 s the point under the cursor is sampled every 100 ms (Measure-AfterCloseSamples), not read once at 2.5 s. The watch starts
        # when Wait-OskClosed returns (oskClosed, pageOskDelivered {active: false} and the hidden window seen), not at the oskClosed entry itself: the time of that
        # wait is not sampled (DW-340).
        $afterWatch = [System.Diagnostics.Stopwatch]::StartNew()
        $afterSamples = New-Object System.Collections.Generic.List[object]
        # One continuous window to 3 s: the checks and the screenshot below come after it, so nothing from the start of the watch to the last sample goes unsampled.
        if ($null -ne $calibration) { Measure-AfterCloseSamples -Label "cursor-after-$($closing.name)" -Calibration $calibration -Watch $afterWatch -Samples $afterSamples -UntilMs 3000 }
        else { Start-Sleep -Milliseconds 3000 }
        $state = Get-State
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$label-closed"; state = $state })
        Assert-Ring -State $state -Step "$label-ring"
        if ($state.inGallery -ne $true -or $state.line -ne 0 -or $state.column -ne 0) { Problem "${label}: the ring is on $($state.uia), line $($state.line), column $($state.column), expected the first result" }
        if ($state.activeIsField -eq $true) { Problem "${label}: the field still has focus" }
        Save-Evidence -Stage "$label-ring-results" -Window $window

        # The cursor, 3 s after the close, stands where it was (drift 0 against `cursor-before-<name>`), hidden (`cursorHandleZero`), and the page holds the hover
        # off (`pointerSheetOn`): a card under it has no `:hover` (`cardHovered` false) and no preview is open, in none of the samples since the close (Get-AfterCloseSampleProblems).
        # Where it stands (`inKeyboard`, `inCard`) is only recorded.
        $afterAt = Get-CursorPhysical
        $flags = Get-CursorFlags
        $inKeyboard = Test-InRect -Point $afterAt -Rect $oskRect
        $inCard = $null
        $previewOpen = $null
        $cardHovered = $null
        $pointerSheetOn = $null
        if ($null -ne $calibration -and $afterSamples.Count -gt 0) {
            $lastAfter = $afterSamples[$afterSamples.Count - 1]
            $inCard = $lastAfter.inCard
            $previewOpen = $lastAfter.previewOpen
            $cardHovered = $lastAfter.cardHovered
            $pointerSheetOn = $lastAfter.pointerSheetOn
        }
        $afterDrift = Get-CursorDrift -From $beforeAt -To $afterAt
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "cursor-after-$($closing.name)"; x = $afterAt.X; y = $afterAt.Y; drift = $afterDrift; inKeyboard = $inKeyboard; inCard = $inCard; cardHovered = $cardHovered; pointerSheetOn = $pointerSheetOn; previewOpen = $previewOpen; cursorFlags = $flags.flags; cursorHandleZero = $flags.handleZero; cursorInfoOk = $flags.ok })
        Note ("{0}: cursor after the close {1},{2}: drift {3} px, inKeyboard {4}, inCard {5}, cardHovered {6}, pointerSheetOn {7}, previewOpen {8}, flags {9}" -f $label, $afterAt.X, $afterAt.Y, $afterDrift, $inKeyboard, $inCard, $cardHovered, $pointerSheetOn, $previewOpen, $flags.flags)
        Save-Evidence -Stage "$label-cursor-after" -Window $window
        if ($afterDrift -gt 0) { Problem "${label}: the cursor moved $afterDrift px from the close of the keyboard ($($beforeAt.X),$($beforeAt.Y) to $($afterAt.X),$($afterAt.Y)); the product must leave it where it is" }
        if ($null -eq $calibration) { Problem "${label}: the cursor could not be placed on the page (no calibration), so inCard, cardHovered and previewOpen were not measured" }
        else {
            foreach ($afterProblem in (Get-AfterCloseSampleProblems -Label $label -Samples $afterSamples.ToArray())) { Problem $afterProblem }
        }
        if (-not $flags.ok) { Problem "${label}: GetCursorInfo failed, so the hidden cursor was not measured" }
        elseif (-not $flags.handleZero) { Problem "${label}: the cursor is shown after the close (GetCursorInfo hCursor is not 0)" }
        Complete-BackShellCheck

        # The keyboard opens again by the keys only. Round "done": the cursor first goes to the control point (a strip of the header without cards, outside the
        # keyboard window) for 3.5 s; the keyboard opens there, nothing moves the cursor, the clip does not engage, and the first click, without a move, is outside
        # the window: the click gate (the window rectangle) swallows it, so the page sees nothing, the field keeps its focus and the keyboard stays open
        # (`reopen-click-done`, ticket 8.20; R5, R6). Round "back": the cursor stays over the card; the keyboard opens without a move (`reopen-open-back`), the clip
        # engages after one arrow key of the panel, and 3 s later no preview is open and the card has no hover. No click there.
        if ($closing.name -eq 'done') {
            Move-CursorTo -X $parkX -Y $parkY
            Start-Sleep -Milliseconds 3500
        }
        [void](Install-ClickRecorder)
        $reopenClicksBefore = Get-ClickCount
        $reopenFocusLostBefore = Get-FocusLostCount
        $reopenClosedBefore = Get-Count -App $app -Msg 'oskClosed'
        $reopenPointerBefore = Get-Count -App $app -Msg 'oskPointerApplied'
        $reopenFrom = Get-CursorPhysical
        $reopenOpenedBefore = Open-OskByDpad -Step "$label-reopen"
        if (-not (Wait-OskOpened -Before $reopenOpenedBefore -Step "$label-reopen")) { throw "${label}: the keyboard did not open again" }
        $reopenAt = Get-CursorPhysical
        $reopenPanel = Invoke-PerMonitor { Get-PanelPoints }
        $reopenMaxInset = Get-MaxClipInset -PanelWidth $reopenPanel.width
        if ($closing.name -eq 'done') {
            $reopenEngagement = Get-ClipEngagement -Rect $reopenPanel.rect -MaxInset $reopenMaxInset
            $reopenInside = Test-InRect -Point $reopenAt -Rect $reopenPanel.rect
            [void](Assert-CursorStill -Stage 'cursor-still-reopen-done' -Before $reopenFrom -After $reopenAt -Extra @{ engaged = $reopenEngagement.engaged; cursorInsideWindow = $reopenInside })
            if ($reopenInside) { Problem "${label}: the control point is inside the keyboard window, so a click outside it was not tested" }
            elseif ($reopenEngagement.engaged) { Problem "${label}: the clip engaged at the reopen with the cursor outside the keyboard window" }
            $native::mouse_event($MOUSEEVENTF_LEFTDOWN, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 60
            $native::mouse_event($MOUSEEVENTF_LEFTUP, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 600
            $reopenState = Get-OskState
            $reopenPageClicks = (Get-ClickCount) - $reopenClicksBefore
            $reopenFocusLost = (Get-FocusLostCount) - $reopenFocusLostBefore
            $reopenClosed = (Get-Count -App $app -Msg 'oskClosed') - $reopenClosedBefore
            $reopenApplied = @(Get-RunEntries -ProcessId $app.Id -Msg 'oskPointerApplied' | Select-Object -Skip $reopenPointerBefore | Where-Object { $_.data.typed -eq $true -or $_.data.deleted -eq $true -or $null -ne $_.data.close })
            $reopenCursorAfter = Get-CursorPhysical
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "reopen-click-$($closing.name)"; at = @($reopenAt.X, $reopenAt.Y); engaged = $reopenEngagement.engaged; pageClicks = $reopenPageClicks; focusLost = $reopenFocusLost; closed = $reopenClosed; open = $reopenState.open; pointerEntries = ((Get-Count -App $app -Msg 'oskPointerApplied') - $reopenPointerBefore); cursorAfter = @($reopenCursorAfter.X, $reopenCursorAfter.Y) })
            Note ("{0}: click at the control point {1},{2} after the reopen: page events {3}, field ended {4}, keyboard closed {5}, open {6}" -f $label, $reopenAt.X, $reopenAt.Y, $reopenPageClicks, $reopenFocusLost, $reopenClosed, $reopenState.open)
            if ($reopenClicksBefore -lt 0 -or $reopenPageClicks -lt 0) { Problem "reopen: the click recorder was not in the page for the click outside the window in $($closing.name)" }
            elseif ($reopenPageClicks -gt 0) { Problem "reopen: a click outside the window in $($closing.name) reached the page" }
            if ($reopenClosed -gt 0 -or -not $reopenState.open) { Problem "reopen: a click outside the window in $($closing.name) closed the keyboard" }
            if ($reopenFocusLost -gt 0) { Problem "reopen: a click outside the window in $($closing.name) ended the field" }
            if ($reopenApplied.Count -gt 0) { Problem "reopen: a click outside the window in $($closing.name) was applied by the keyboard" }
            [void](Assert-CursorStill -Stage 'cursor-still-reopen-click-done' -Before $reopenAt -After $reopenCursorAfter)
        }
        else {
            # One arrow key of the panel runs the clip again (the first recompute that follows the open): the cursor over the card is inside the window, so the clip engages.
            [void](Press-OskKey -Key 'right' -Step "$label-reopen-key")
            Start-Sleep -Milliseconds 300
            $reopenEngagement = Get-ClipEngagement -Rect $reopenPanel.rect -MaxInset $reopenMaxInset
            Start-Sleep -Seconds 3
            $reopenAfterAt = Get-CursorPhysical
            $reopenPreview = $null
            $reopenHovered = $null
            $reopenSheetOn = $null
            if ($null -ne $calibration -and $null -ne $cursorTarget) {
                $reopenCss = ConvertTo-CssPoint -Calibration $calibration -X $reopenAfterAt.X -Y $reopenAfterAt.Y
                $reopenFacts = Get-CssPointFacts -X $reopenCss.x -Y $reopenCss.y
                $reopenPreview = $reopenFacts.previewOpen
                $reopenHovered = $reopenFacts.cardHovered
                $reopenSheetOn = $reopenFacts.pointerSheetOn
            }
            # Ticket 11.17 (DW-298): the clip is asked about only when the cursor really stands inside the reopened window; the window can stand elsewhere than at the first open.
            $reopenInsideWindow = Test-InRect -Point $reopenFrom -Rect $reopenPanel.rect
            [void](Assert-CursorStill -Stage 'reopen-open-back' -Before $reopenFrom -After $reopenAfterAt -Extra @{ engaged = $reopenEngagement.engaged; insetOneToMax = $reopenEngagement.inset1; previewOpen = $reopenPreview; cardHovered = $reopenHovered; pointerSheetOn = $reopenSheetOn; cursorInsideWindow = $reopenInsideWindow; window = @($reopenPanel.rect.Left, $reopenPanel.rect.Top, $reopenPanel.rect.Right, $reopenPanel.rect.Bottom) })
            $reopenVerdict = Get-ReopenClipVerdict -Label $label -CursorInside $reopenInsideWindow -Engaged $reopenEngagement.engaged -ClipText "$($reopenEngagement.clip.Left),$($reopenEngagement.clip.Top),$($reopenEngagement.clip.Right),$($reopenEngagement.clip.Bottom)"
            if ($reopenVerdict.problem.Length -gt 0) { Problem $reopenVerdict.problem }
            if ($reopenVerdict.notApplicable.Length -gt 0) { $stepsNotApplicable.Add($reopenVerdict.notApplicable); [void]$stepsPartNotApplicable.Add($script:currentStep) }
            if ($reopenPreview -eq $true) { Problem "${label}: a hover preview opened with the keyboard open over a card" }
            if ($reopenHovered -eq $true) { Problem "${label}: the card under the cursor has the hover with the keyboard open" }
            if ($null -ne $calibration -and $null -ne $cursorTarget -and $reopenSheetOn -ne $true) { Problem "${label}: the page does not hold the sheet with pointer-events none with the keyboard open" }
        }
        $reopenClosedBefore = Get-Count -App $app -Msg 'oskClosed'
        $reopenDeliveredBefore = Get-Count -App $app -Msg 'pageOskDelivered'
        $reopenBackFrom = Get-CursorPhysical
        [void](Press-OskKey -Key 'back' -Step "$label-reopen-back")
        Wait-OskClosed -ClosedBefore $reopenClosedBefore -DeliveredBefore $reopenDeliveredBefore -Reason 'back' -Step "$label-reopen-back"
        Start-Sleep -Milliseconds 1000
        [void](Assert-CursorStill -Stage "cursor-still-reopen-back-$($closing.name)" -Before $reopenBackFrom)

        # The positive control of the detector, once, with the keyboard closed (ticket 8.23): two trusted relative moves on the card wake the page (the cursor shows, the
        # sheet with pointer-events goes off, the card has the hover) and then the same point over the card must open the preview within 4 s, or the detector sees
        # nothing. The two moves reach `window` (`wakeSeen`): when they do not, the sheet swallows the mouse, the run is `blocked` for the ticket and the record says why.
        if ($closing.name -eq 'back' -and $null -ne $calibration -and $null -ne $cursorTarget) {
            [void](Install-MouseRecorder)
            # Evidence of what the page hears: every `mousemove` with its trust flag and screen point (the last 40), to tell a real move from a synthetic one.
            [void](Invoke-PageEvaluate -Expression "(()=>{const f=console.info;if(!f.msTrace){f.msTrace=[];window.addEventListener('mousemove',(e)=>{f.msTrace.push([Math.round(performance.now()),e.isTrusted,e.screenX,e.screenY,e.clientX,e.clientY]);if(f.msTrace.length>40)f.msTrace.shift();},true);}return f.msTrace.length;})()")
            $wakeBase = (Get-MouseSeen).n
            Move-CursorBy -Dx 4 -Dy 0
            Start-Sleep -Milliseconds 150
            Move-CursorBy -Dx -4 -Dy 0
            Start-Sleep -Milliseconds 300
            $wakeSeen = ((Get-MouseSeen).n -gt $wakeBase)
            $wakeFacts = Get-CssPointFacts -X $css.x -Y $css.y
            $wakeFlags = Get-CursorFlags
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'preview-control-wake'; wakeSeen = $wakeSeen; pointerSheetOn = $wakeFacts.pointerSheetOn; cardHovered = $wakeFacts.cardHovered; previewOpen = $wakeFacts.previewOpen; cursorHandleZero = $wakeFlags.handleZero; trace = (Invoke-PageEvaluate -Expression 'JSON.stringify(console.info.msTrace||[])') })
            $controlWatch = [System.Diagnostics.Stopwatch]::StartNew()
            $controlSign = 1
            $control = $null
            $controlFlags = $null
            # Ticket 11.17 (DW-276): every step is a sample, and the hover and the preview are latched over all of them (Get-PreviewControlProblems); the loop ends when both
            # were seen or after 4 s. The preview's modal covers the card, so the last sample alone has no hover.
            $controlSamples = New-Object System.Collections.Generic.List[object]
            do {
                Start-Sleep -Milliseconds 700
                # A step of 4 px (2 CSS px at a device ratio of 2): a 1 px step is below the resolution of the page's mouse events (evidence of E2E attempt 1, dev #2), so the
                # page would not recompute `:hover` after the sheet lifted, and the idle clock of 3 s would hide the cursor again before the preview opened.
                Move-CursorBy -Dx (4 * $controlSign) -Dy 0
                $controlSign = -$controlSign
                Start-Sleep -Milliseconds 100
                $controlAt = Get-CursorPhysical
                $controlCss = ConvertTo-CssPoint -Calibration $calibration -X $controlAt.X -Y $controlAt.Y
                $control = Get-CssPointFacts -X $controlCss.x -Y $controlCss.y
                $controlFlags = Get-CursorFlags
                $controlSamples.Add([pscustomobject]@{ seconds = [math]::Round($controlWatch.Elapsed.TotalSeconds, 2); pointerSheetOn = $control.pointerSheetOn; cardHovered = $control.cardHovered; previewOpen = $control.previewOpen; cursorHandleZero = $controlFlags.handleZero })
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'preview-control-step'; seconds = [math]::Round($controlWatch.Elapsed.TotalSeconds, 2); x = $controlAt.X; y = $controlAt.Y; pointerSheetOn = $control.pointerSheetOn; cardHovered = $control.cardHovered; previewOpen = $control.previewOpen; cursorHandleZero = $controlFlags.handleZero; hit = $control.hit })
            } until ((@($controlSamples | Where-Object { $_.cardHovered -eq $true }).Count -gt 0 -and @($controlSamples | Where-Object { $_.previewOpen -eq $true }).Count -gt 0) -or $controlWatch.Elapsed.TotalSeconds -ge 4)
            $hoverSeen = @($controlSamples | Where-Object { $_.cardHovered -eq $true }).Count -gt 0
            $previewSeen = @($controlSamples | Where-Object { $_.previewOpen -eq $true }).Count -gt 0
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'preview-control'; x = $controlAt.X; y = $controlAt.Y; wakeSeen = $wakeSeen; inCard = $control.inCard; hovered = $control.cardHovered; hoverSeen = $hoverSeen; previewSeen = $previewSeen; samples = $controlSamples.Count; pointerSheetOn = $control.pointerSheetOn; cursorHandleZero = $controlFlags.handleZero; previewOpen = $control.previewOpen; seconds = [math]::Round($controlWatch.Elapsed.TotalSeconds, 1); trace = (Invoke-PageEvaluate -Expression 'JSON.stringify(console.info.msTrace||[])') })
            Save-Evidence -Stage 'results-preview-control' -Window $window
            foreach ($controlProblem in (Get-PreviewControlProblems -Wake ([pscustomobject]@{ wakeSeen = $wakeSeen }) -Samples $controlSamples.ToArray())) { Problem $controlProblem }
            Move-CursorTo -X $parkX -Y $parkY
            Start-Sleep -Milliseconds 500
        }
    }
    if ((Get-Count -App $app -Msg 'oskWindowActivated') -ne $activatedBeforeCursorRounds) { Problem '7: the keyboard window reported an activation during the cursor rounds' }
}
catch {
    $script:stoppedIn = $script:currentStep
    if ($script:notApplicable.Length -eq 0) { $problems.Add(('[{0}] run aborted: {1}' -f $script:currentStep, $_.Exception.Message)) }
}
finally {
    $script:currentStep = 'cleanup'
    Invoke-RunCleanup -Actions @(
        {
            try {
                try {
                    if ($null -ne $app -and -not $app.HasExited) {
                        [void]$app.CloseMainWindow()
                        if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
                    }
                }
                catch { $problems.Add('[cleanup] ' + $_.Exception.Message) }
                foreach ($process in @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue)) {
                    $path = try { $process.Path } catch { $null }
                    if ($null -ne $path -and $path.StartsWith($installApp, [StringComparison]::OrdinalIgnoreCase)) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
                }
                # A killed App never released its cursor clip, and the clip belongs to the whole system: free the mouse whatever ended the run.
                [void]$native::ClipCursor([IntPtr]::Zero)
                Remove-TestProfile
            }
            catch { $problems.Add('[cleanup] ' + $_.Exception.Message) }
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
    ) -OnProblem { param($Message) $problems.Add('[cleanup] ' + $Message) }
}

# --- The end of the run: what the whole log says. ---
$script:currentStep = 'end'
if ($runIds.Count -gt 0) {
    $runId = $runIds[0]
    $lines = @(Get-RunEntries -ProcessId $runId -Raw)
    $activations = @($lines | Where-Object { $_.Contains('"msg":"oskWindowActivated"') }).Count
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'end-log'; lines = $lines.Count; oskWindowActivated = $activations })
    if ($activations -ne 0) { Problem "the keyboard window reported an activation $activations times (oskWindowActivated)" }
    # The text the check typed, in the log of the app and in the evidence: the page compared it, nothing may have copied it.
    $log = ($lines -join "`n")
    if ($log.Contains($Marker)) { Problem 'the typed marker is in the app log' }
    # The Polish letter, as the character and as the \u escape a JSON log writes it (ticket 8.5, R7).
    if ($log.Contains($PolishA) -or $log -match '\\u0105' -or $log -match '\\u0104') { Problem 'the Polish letter of the word is in the app log' }
    if ([System.IO.File]::ReadAllText($evidenceJsonl).Contains($Marker)) { Problem 'the typed marker is in the evidence' }
    # Ticket 8.13 (retro F25): the Actions of the panel leave no sequence in the log that spells the typed text. Get-OskShowLeaks of the module cuts the log
    # into shows (`oskOpened` to the `oskClosed` of the same showId) and counts, inside them: `action` entries of a panel key (Home and Keyboard stay),
    # `oskActionApplied` with `kind` or `phase`, any other entry with a panel `kind` or a raw key code (`vk`, `usage`), and entries of the keyboard port with a
    # field outside its list. Those counts are the gate. The replay of the panel keys through the panel model (Get-OskReplayText, a fresh panel starts on q)
    # is diagnostic evidence only; the replayed text is never printed or written, only its length and whether it holds the marker.
    $leaks = Get-OskShowLeaks -Entries @(Get-RunEntries -ProcessId $runId) -Marker $Marker
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'end-replay'; shows = $leaks.shows; panelActionEntries = $leaks.panelActionEntries; oskActionAppliedWithKind = $leaks.appliedWithKind; otherKeyEntries = $leaks.otherKeyEntries; fieldsOutsideList = $leaks.fieldsOutsideList; replayLength = $leaks.replayLength; replayHoldsMarker = $leaks.replayHoldsMarker })
    Note "keyboard shows in the app log: $($leaks.shows); action entries of panel keys inside them: $($leaks.panelActionEntries); oskActionApplied with kind or phase: $($leaks.appliedWithKind); other entries with a panel kind or key code: $($leaks.otherKeyEntries); keyboard entries with a field outside the list: $($leaks.fieldsOutsideList); replayed text holds the marker: $($leaks.replayHoldsMarker)"
    if ($leaks.shows -eq 0) { Problem 'the app log holds no oskOpened with a showId, so the replay of the typed text was not checked' }
    if ($leaks.panelActionEntries -gt 0) { Problem "the app log holds $($leaks.panelActionEntries) action entries of panel keys while the keyboard was open (the sequence of kinds spells the typed text)" }
    if ($leaks.appliedWithKind -gt 0) { Problem "the app log holds $($leaks.appliedWithKind) oskActionApplied entries with kind or phase (the sequence of kinds spells the typed text)" }
    if ($leaks.otherKeyEntries -gt 0) { Problem "the app log holds $($leaks.otherKeyEntries) other entries with a panel kind or a raw key code while the keyboard was open" }
    if ($leaks.fieldsOutsideList -gt 0) { Problem "the app log holds $($leaks.fieldsOutsideList) keyboard entries with a field outside their list (AD-9, AD-13)" }
    if ($leaks.replayHoldsMarker) { Problem 'the typed marker can be replayed from the app log' }
    $evidenceText = [System.IO.File]::ReadAllText($evidenceJsonl)
    if ($evidenceText.Contains($PolishA) -or $evidenceText -match '\\u0105' -or $evidenceText -match '\\u0104') { Problem 'the Polish letter of the word is in the evidence' }
    $warnings = @($lines | Where-Object { $_.Contains('"level":"warn"') -or $_.Contains('"level":"error"') } | ForEach-Object { try { ($_ | ConvertFrom-Json).msg } catch { 'unparsed' } } | Group-Object | ForEach-Object { '{0} x{1}' -f $_.Name, $_.Count })
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'end-warnings'; warnings = $warnings })
    Note ('warn and error entries of the run: ' + $(if ($warnings.Count -gt 0) { $warnings -join ', ' } else { 'none' }))
    $allowedWarnings = @('appIconMissing', 'trustedKeyRejected')
    foreach ($entry in @($lines | Where-Object { $_.Contains('"level":"warn"') -or $_.Contains('"level":"error"') })) {
        $parsed = try { $entry | ConvertFrom-Json } catch { $null }
        if ($null -ne $parsed -and $allowedWarnings -notcontains $parsed.msg -and ($parsed.src -in @('osk', 'window') -or $parsed.msg -match '^(oskPort|textInsert|pageOsk|oskWindow)')) { Problem "an entry of the keyboard at warn or error: $($parsed.msg)" }
    }
}
Assert-NoProfileId -Text ([System.IO.File]::ReadAllText($evidenceJsonl)) -Where 'measurements.jsonl'
Write-OskSteps -Facts @{ Scenario = $OskScenario; Problems = $problems.ToArray(); Entered = @($stepRecord.Begun); StoppedIn = $script:stoppedIn; NotApplicable = $script:notApplicable; PartNotApplicable = @($stepsPartNotApplicable) } -Ledger $stepLedger

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($knownRed.Count -gt 0) {
    # Named, not hidden (AGENTS.md, "Acceptance and verification"): the step and its DW entry are in each line, and the summary keeps the list.
    Write-Host ('KNOWN RED ({0}, a DW entry owns each; -StrictKnownRed makes them problems):' -f $knownRed.Count) -ForegroundColor Yellow
    $knownRed | ForEach-Object { Write-Host ('  - ' + $_) -ForegroundColor Yellow }
}
if ($problems.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = 1; problems = @($problems); knownRed = @($knownRed) })
    exit 1
}
if ($script:notApplicable.Length -gt 0) {
    Write-Host ('VERDICT not applicable: ' + $script:notApplicable) -ForegroundColor Yellow
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = 2; notApplicable = $script:notApplicable; knownRed = @($knownRed) })
    exit 2
}
if ($stepsNotApplicable.Count -gt 0) {
    # Every other step passed; the PASS sentence below would claim what these steps did not measure.
    Write-Host ('VERDICT not applicable: every other step passed, but ' + ($stepsNotApplicable -join '; ')) -ForegroundColor Yellow
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = 2; stepsNotApplicable = @($stepsNotApplicable); knownRed = @($knownRed) })
    exit 2
}
Write-Host ('VERDICT PASS' + $(if ($knownRed.Count -gt 0) { " with $($knownRed.Count) KNOWN RED (listed above)" } else { '' }) + ': the keyboard window of the product opened over the search field of Netflix and was the window under the pointer at 5 points, the foreground, the page focus and the field stayed with Edge, the field was input-active with no ring, letters of the D-pad reached /search?q= within 3 s, the cursor stopped on the edge of the window, followed the keys, clicked and deleted without activating anything and a click outside was swallowed, a word with a digit, a space and a Polish letter went through 123, Usun, Spacja and long OK into /search?q=, Home closed it every time and OK on the field opened it again, a new document with the keyboard open got osk{active:true} again and the keyboard stayed open, no end of the field was reported while it typed, a foreign window on top changed nothing, a field remembered outside Foreground opened nothing on the return and the keyboard button opened the keyboard, the keyboard button also opened and closed it without a field over the page (with the hint, 86 stage pixels higher, nothing typed) and over the home screen (shellOsk in the snapshot), Gotowe and Back closed it with the ring on the results, and the window never reported an activation.') -ForegroundColor Green
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; code = 0; knownRed = @($knownRed) })
exit 0
