---
id: 43
type: story
title: "Hak LL skryptu biegu: offsety i bity flag sprawdzone bez pulpitu, wstrzyknięcie `SendInput` i `SetCursorPos` w przypadku pulpitu"
parent: backlog
covers: []
after: ["MED-152"]
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-156"
remote: "nimbalyst://MED-156"
tracker_status: done
---

# Hak LL skryptu biegu: offsety i bity flag sprawdzone bez pulpitu, wstrzyknięcie `SendInput` i `SetCursorPos` w przypadku pulpitu

## Description

Źródło: DW-515 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Hak LL nie ma testu na pulpicie…”). Ticket zamyka część kodu DW-515. Pomiar na pulpicie idzie do pierwszego żywego biegu (L5), bo sesja agenta nie uruchamia przypadków pulpitu (AD-21).

Skrypt biegu mierzy bezczynność hakiem LL (typ C# `MediaStationLiveRun.InputHook` w `tools/live-run/idle.ps1`): `OnKeyboard` czyta flagi z offsetu 8, `OnMouse` z offsetu 12, a `ConvertTo-LiveRunInputEvent` czyta bity `0x10` (klawiatura) i `0x01` (mysz) jako „wstrzyknięte”. Self-test sprawdza mapowanie flag tylko na liczbach z ręki i tylko kompiluje typ haka. Błędny offset albo bit zamieniłby wejście człowieka na wstrzyknięte (żywy bieg przy użytkowniku) albo wejście checku na wejście człowieka (każdy check z `SendInput` albo `SetCursorPos` kończy się `user-returned`). Nikt nie zmierzył, czy ruch kursora przez `SetCursorPos` ma flagę wstrzyknięcia.

Ticket dodaje dwie rzeczy:

- przypadek self-testu bez pulpitu, który porównuje offsety i bity haka z układem struktur Win32 (`KBDLLHOOKSTRUCT`, `MSLLHOOKSTRUCT`) i z wartościami `LLKHF_INJECTED`, `LLMHF_INJECTED`;
- przypadek pulpitu (lista `$desktopCases` w `tools/check-checks-module.ps1`, którą L5 żywego biegu uruchamia przez `-DesktopOnly`), który startuje hak, wstrzykuje klawisz i mysz przez `SendInput` i ruch kursora przez `SetCursorPos` i zapisuje, co hak widzi.

Priorytet wysoki (P1): ta zmiana jest przed `live_run = true` (retro epic-zywy-bieg-raz-na-epike, E3). Kolejność: po backlog-39 (ten sam skrypt biegu). Nie biegnie obok ticketu 7.7 (epic-nocna-sonda-dryfu, zmienia `tools/live-run.ps1`). Ticket 45 idzie po tym tickecie.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` w PowerShell 7 i w Windows PowerShell 5.1, oba `SELFTEST PASS`; mutacja offsetu albo bitu daje czerwień przypadku na asercji z nazwą przypadku; `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` zielony (reguły AST listy pulpitu); `pwsh -NoProfile -File tools/test-coverage-map.ps1` zielony; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Przypadek pulpitu: `not-applicable`, powód `live checks off` (ticket go nie uruchamia). Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Offsety pól `flags` są zgodne z Win32**
   **Given** typ haka i definicje struktur `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT` z układem sekwencyjnym
   **When** self-test bez pulpitu porównuje offset pola `flags` każdej struktury (`Marshal.OffsetOf`) z offsetem, którego hak używa
   **Then** oba offsety są równe; offset zmieniony mutacją daje `CASE FAIL`

2. **REQ-02: Bity wstrzyknięcia są zgodne z Win32**
   **Given** wartości `LLKHF_INJECTED` i `LLMHF_INJECTED`
   **When** self-test porównuje je z bitami `ConvertTo-LiveRunInputEvent`
   **Then** wartości są równe; bit zmieniony mutacją daje `CASE FAIL`

3. **REQ-03: Przypadek pulpitu dla `SendInput`**
   **Given** przypadek na liście `$desktopCases` w `tools/check-checks-module.ps1`
   **When** L5 żywego biegu go uruchamia (`-DesktopOnly`)
   **Then** przypadek startuje hak, wstrzykuje klawisz i ruch myszy przez `SendInput` i daje `CASE PASS` tylko wtedy, gdy `Stop` haka zwraca `Injected = $true` dla obu zdarzeń

4. **REQ-04: Przypadek pulpitu mierzy `SetCursorPos`**
   **Given** przypadek z REQ-03 albo osobny przypadek pulpitu
   **When** przypadek przesuwa kursor przez `SetCursorPos`
   **Then** linia `CASE` nazywa zmierzoną wartość flagi wstrzyknięcia dla ruchu kursora; brak zdarzenia haka daje `CASE FAIL` z tym tekstem

5. **REQ-05: Mapa zna nowe przypadki pulpitu**
   **Given** `tools/coverage-map.json`
   **When** biegnie `tools/test-coverage-map.ps1`
   **Then** każdy nowy przypadek pulpitu ma pozycję `desktop:check-checks-module#<przypadek>`, a test mapy jest zielony

6. **REQ-06: Wpis DW jest aktualny**
   **Given** wpis DW-515
   **When** ticket się kończy
   **Then** DW-515 ma linię `Update` z odnośnikiem do backlog-43, nazwami nowych przypadków i tym, co zostaje: pomiar zdarzenia sprzętowego człowieka i flagi `SetCursorPos` w pierwszym żywym biegu (L5) albo w odbiorze na UM760

## Boundaries

- Poza ticketem: każdy przypadek pulpitu w sesji agenta (AGENTS.md: `check-checks-module.ps1` tylko z `-NoDesktop`), przełącznik `live_run` i każdy żywy bieg.
- Poza ticketem: reguła dla checków z kursorem, gdy `SetCursorPos` nie ma flagi wstrzyknięcia. Pierwszy żywy bieg ją pokaże; wtedy Lead pisze ticket naprawczy.
- Poza ticketem: tekst AD-21 i AD-22, `fp-lead-core`, AGENTS.md.
- Must not change: progi i reguły bezczynności (`Get-IdleVerdict`), wynik `user-returned`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-515 (źródło)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-21 (bezczynność, przypadki pulpitu tylko w żywym biegu), AD-22 (L5)
- source plan — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-skrypt-biegu-bezczynnosc-przed-pozycjami-i-miedzy-nimi-hak-w-plan.md, `## Review Triage Log`
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, E3
- win32 — dokumentacja Microsoft `KBDLLHOOKSTRUCT` i `MSLLHOOKSTRUCT` (pola `flags`, `LLKHF_INJECTED`, `LLMHF_INJECTED`)
- tool — tools/live-run/idle.ps1 (`MediaStationLiveRun.InputHook`, `ConvertTo-LiveRunInputEvent`), tools/live-run.ps1 (`-SelfTest`), tools/check-checks-module.ps1 (`$desktopCases`, `-DesktopOnly`)

## Notes

- Decision: DW-515 to ticket backlogu; część kodu jest przed `live_run = true`; pomiar na pulpicie zostaje w DW-515 do pierwszego żywego biegu (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: przypadek pulpitu idzie na listę `$desktopCases` w `check-checks-module.ps1`, bo L5 żywego biegu już uruchamia `check-checks-module.ps1 -DesktopOnly` (`tools/live-run.ps1`, opis L5); nowy przypadek nie potrzebuje nowej drogi w skrypcie biegu (2026-12-22 (auto)).
- Decision: `after` 39: ten sam skrypt biegu, unikamy konfliktu scalania; ticket nie biegnie obok ticketu 7.7 (2026-12-22 (auto)).
- Decision: priorytet wysoki (P1), ryzyko `medium`: zły offset albo bit daje fałszywe `user-returned` albo żywy bieg przy użytkowniku (2026-12-22 (auto)).
- Decision: `hitl: false`; przypadek pulpitu i żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-23 (auto): zmergowany razem z backlog-43 i 48 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `fb933e97`.
