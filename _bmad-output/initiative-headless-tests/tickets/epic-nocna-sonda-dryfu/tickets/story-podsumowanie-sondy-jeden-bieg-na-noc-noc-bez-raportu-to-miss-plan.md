---
title: 'Podsumowanie sondy: jeden bieg na noc, noc bez raportu to missed, powiadomienie lokalne'
type: feature
ticket: '6'
created: '2026-12-22'
status: built
baseline_revision: '245e44e82d961986580a9d411f9797e6f7dab960'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R6, R4

**Problem:** Sonda dryfu (AD-23) nie ma jeszcze reguły „jeden bieg na noc” ani podsumowania nocy. Noc bez raportu nie ma wyniku, więc wygląda jak cisza, a nie jak `missed`. Wynik `drift` albo `error` nie ma też lokalnego powiadomienia, więc nikt go nie widzi rano.

**Approach:** Nowe narzędzie Node `tools/drift-probe-summary.mjs`: czyste funkcje na faktach (`alreadyRanTonight`, `summarize`, `probeOutcome`, okno nocy) i cienka warstwa plików. Czyta `report.json` biegów z `trigger: probe`, pisze `summary.json` i przy `drift` albo `error` pisze `last-alert.txt` i woła szew powiadomienia (domyślnie toast Windows z Windows PowerShell 5.1). Okno godzin czyta z nowego `tools/drift-probe.config.json` (okno puste: odmowa `no-window`).

## Boundaries & Constraints

**Always:**
- C1, AD-23 „Czytelnik raportu”: nic nie idzie do usługi zewnętrznej. Narzędzie nie ma żadnego wywołania sieci (`fetch`, `node:http`, `node:https`, `node:net`, `node:tls`, `node:dgram`, `WebSocket`, adres `http://` albo `https://`, `Invoke-WebRequest`, `Invoke-RestMethod`, `Net.WebClient`); test to sprawdza na tekście źródła.
- AD-23 „Wynik”: noc w oknie bez raportu sondy to `missed`; `missed` nie jest `pass` i nie jest `could-not-run`. Raport bez dowodu `pass` nigdy nie daje `pass`.
- Narzędzie tylko czyta katalog biegów: nie zmienia, nie przenosi i nie usuwa żadnego pliku w nim. Nie commituje. Pisze tylko `summary.json` i `last-alert.txt` w katalogu wyjścia (domyślnie `%LOCALAPPDATA%\MediaStation\drift-probe\`, poza repo).
- Bez okna godzin (`windowStart` albo `windowEnd` puste lub brak) narzędzie odmawia z powodem `no-window` i nic nie pisze. Nie zgaduje okna.
- Czasy w `summary.json` są w UTC (`toISOString()`); okno jest w czasie lokalnym maszyny (`HH:mm`, jak wyzwalacz Task Scheduler).
- Żaden test nie woła domyślnego szwu toastu i nie pokazuje prawdziwego toastu: test zawsze podaje własny `sink`.
- Testy piszą tylko w katalogach z `mkdtempSync`; `git status` po testach pokazuje tylko pliki tego ticketu.

**Never:**
- Zmiana `tools/live-run.ps1`, `tools/live-run/*.ps1` i pozycja sondy w skrypcie biegu, klucz `allowLocked` w config: to wpis 7.7.
- Rejestracja zadania, skrypt zadania planisty: wpis 7.8. Wpisanie okna godzin do config i do AD-23: krok użytkownika po pomiarze (7.9).
- Zmiana skilli `fp-*` (Program Lead i Backlog Lead czytają raporty): `process:` w handoffie, nie ten wpis.
- Nowa biblioteka npm albo moduł PowerShell; usługa zewnętrzna; e-mail; Nimbalyst `notify_user`.
- Żywy check, aplikacja, Edge, konto Netflix, prawdziwy toast w teście.

## I/O & Edge-Case Matrix

Okno w przykładach: `01:00`–`04:00` (jedna data) albo `23:00`–`02:00` (przez północ). Daty testu to `new Date(r, m, d, h, min)` (czas lokalny), poza dniami zmiany czasu.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R4-T1 | Raport sondy tej nocy | okno 01:00–04:00; raport `probe` o 01:05; `now` 02:00 tego dnia | `alreadyRanTonight` = `true` | — |
| R4-T2 | Noc przez północ | okno 23:00–02:00; raport `probe` o 23:30 dnia D; `now` 01:00 dnia D+1 | `true` | — |
| R4-T3 | Raport z poprzedniej nocy (ujemny) | okno 01:00–04:00; raport o 01:05 dnia D−1; `now` 02:00 dnia D | `false` | — |
| R4-T4 | Inny `trigger` (ujemny) | raport `epic` (i `measure`) o 01:05; `now` 02:00 | `false` | — |
| R4-T5 | `now` poza oknem | okno 01:00–04:00; raport o 01:05; `now` 12:00 | `false` (nie ma bieżącej nocy) | — |
| R4-T6 | Brak okna | `windowStart: ""` albo brak klucza | funkcje rzucają `WindowError` z `reason: 'no-window'`; CLI: JSON `{ "result": "refused", "reason": "no-window" }`, kod 2, brak `summary.json` | okno złe (`25:00`, `start == end`): kod 1, `reason: 'bad-window'` |
| R6-S1 | Trzy noce, środkowa bez raportu | okno 01:00–04:00, `nights` 3; raporty `pass` w nocy D−2 i D; `now` D 05:00 | noce D−2 `pass`, D−1 `missed` (`runId: null`), D `pass` | ujemny: wynik nocy D−1 ≠ `pass` i ≠ `could-not-run` |
| R6-S2 | Wynik z raportu | pozycja `drift-probe`: `pass`; `fail`+`drift`; `fail`+`error`; `fail`+inny powód; `could-not-run`+`limit`; `not-applicable` | `pass`; `drift`; `error`; `error`; `could-not-run` (powód `limit`); `error` | ujemny: raport `green` bez pozycji `drift-probe` daje `error`, nie `pass` |
| R6-S3 | Bez pozycji sondy | raport `verdict: could-not-run`, `items: []` | `could-not-run` | raport `green`/`red` bez pozycji: `error` |
| R6-S4 | Dwa raporty w jednej nocy | `pass` o 01:05 i `could-not-run busy` o 02:00 | wynik nocy z najwcześniejszego: `pass`, jego `runId` | — |
| R6-S5 | Noc w toku | `now` 02:00 w oknie, bez raportu tej nocy | bieżąca noc nie jest na liście; lista ma `nights` nocy zakończonych | z raportem: bieżąca noc jest na liście |
| R6-A1 | Alert `drift`/`error` | ostatnia noc listy ma `drift` (osobno `error`) | `last-alert.txt` = jedno zdanie z wynikiem, `runId` i datą nocy; `sink` wołany raz z `{ outcome, runId, date, text }` | — |
| R6-A2 | Bez alertu (ujemny) | ostatnia noc `pass` (osobno `missed`, `could-not-run`) | brak zapisu `last-alert.txt`, `sink` nie wołany | — |
| R6-A3 | Ten sam alert drugi raz | drugi bieg na tych samych raportach | `last-alert.txt` bez zmiany, `sink` nie wołany; wynik `alert: 'same'` | — |
| R6-A4 | Szew rzuca | `sink` rzuca wyjątek | `summary.json` i `last-alert.txt` zapisane; wynik `toast: 'failed'`, kod 0 | — |
| R4-F1 | Pliki | katalog biegów z raportami, `tree\`, folder bez `report.json`, `report.json` z błędnym JSON | `summary.json` w `--out` (UTC); zły raport w `unreadable` po nazwie folderu; pliki raportów bez zmiany (treść i `mtime`) | brak katalogu biegów: wszystkie noce `missed`, kod 0 |
| C1-N1 | Brak sieci | tekst `tools/drift-probe-summary.mjs` | żaden wzorzec sieci z listy „Always” | ujemny: ta sama funkcja wykrywa `fetch(` w próbce |

</intent-contract>

## Code Map

- `tools/live-run/report.ps1:19` -- `runId` = `^\d{8}T\d{6}Z-[0-9a-f]{6}$`; tylko foldery o tej nazwie są biegami. `:23-34` czas UTC `yyyy-MM-ddTHH:mm:ss.fffZ` (`Date.parse` go czyta). `:89-120` `New-LiveRunReport`: pola `schemaVersion`, `runId`, `trigger`, `scope`, `machine`, `sha`, `startedAt`, `endedAt`, `verdict`, `items[]` (`id`, `mapStatus`, `result`, `reason`, `evidence`). Tylko do odczytu.
- `tools/live-run/start.ps1:126-128` -- katalog biegów `%LOCALAPPDATA%\MediaStation\live-runs`; ma też folder `tree` (worktree biegu), którego narzędzie nie czyta. Tylko do odczytu.
- AD-22 („Raport”), AD-23 („Wyzwalacz”, „Wynik”, „Czytelnik raportu”) w `architecture-mediastation.md:1346-1352`, `:1366-1393`. Odmowa przy `live_run = false` nie daje `report.json` (`:1343`), więc taka noc to `missed`.
- `tickets.toml` wpis 7 (7.7) -- konsument: pozycja `id = "drift-probe"`, `result` `pass`/`fail` (powód `drift` albo `error`)/`could-not-run` (powód z 7.5); drugi bieg w nocy daje `could-not-run busy`. 7.7 woła `alreadyRanTonight` przez CLI `tonight` tego narzędzia.
- `tools/drift-probe-screens.mjs`, `tools/drift-probe-screens.d.mts` -- wzór modułu (komentarz nagłówka z listą eksportów, komunikaty `drift-probe-...: `) i pliku `.d.mts` (komentarz o `moduleResolution: bundler`).
- `tools/drift-probe-assess.mjs:1-32` -- wzór CLI: jeden obiekt JSON na stdout, kody wyjścia w stałej, eksport `main` dla testu.
- `tools/drift-probe-screens.test.mjs:1-24` -- wzór testu: nagłówek z poleceniem `node --test`, `node:test`, `node:assert/strict`, `mkdtempSync(join(tmpdir(), ...))`.
- `tools/run-all-check-selftests.ps1:172` -- krok `selftests` bramki bierze każdy `tools/*.test.mjs`; nowy test wchodzi sam. Inwentarz `node` bramki dostaje wiersze `tools/drift-probe-summary.test.mjs#...`.
- `tools/netflix-probe-common.mjs` -- NIE importować: ma `BASE = 'https://...'` i klienta CDP; `%LOCALAPPDATA%` narzędzie czyta samo z `env`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe.config.json` -- nowy plik: `{ "windowStart": "", "windowEnd": "", "nights": 7 }` (UTF-8 bez BOM, `\n`) -- okno puste do pomiaru (7.9); `nights` 7 = retencja 7 zrzutów (AD-23). 7.7 doda `allowLocked`, więc czytnik przyjmuje nieznane klucze.
- [x] `tools/drift-probe-summary.mjs` -- nowy moduł i CLI wg Design Notes: `parseWindow`, `WindowError`, `nightAt`, `alreadyRanTonight`, `probeOutcome`, `summarize`, `alertText`, `readProbeReports`, `writeSummary`, `toastSink`, `NETWORK_PATTERNS`, `findNetworkCalls`, `main` -- jedna noc na bieg (7.7), `missed`, powiadomienie lokalne.
- [x] `tools/drift-probe-summary.d.mts` -- typy eksportów, jak `tools/drift-probe-screens.d.mts` -- moduł `.mjs` z typami dla konsumentów TypeScript.
- [x] `tools/drift-probe-summary.test.mjs` -- jeden test na każdy wiersz macierzy (nazwa testu zaczyna się od ID wiersza), w tym przypadki ujemne; CLI przez `spawnSync(process.execPath, [tool, ...])` tylko dla R4-T6 (kod 2) i kodu 1 przy złym argumencie; reszta przez `main({ argv, env, now, sink })` -- verify (1)–(5) ticketu, przypadek ujemny na każdy przypadek (verify epiki).
- [x] Plan, `## Implementation Notes` -- zapisać kształt CLI `tonight` dla 7.7 i spróbować `tickets.py note epic-nocna-sonda-dryfu 7 "..."`; przy odmowie (`store is nimbalyst`, jak w 7.4) linia idzie pod `Open` w handoffie -- 7.7 jest konsumentem.

**Acceptance Criteria:**
- R4: WHEN `tools/drift-probe.config.json` ma puste okno, `node tools/drift-probe-summary.mjs summary` shall wypisać `{"result":"refused","reason":"no-window"}`, zakończyć się kodem 2 i nie utworzyć `summary.json`.
- R4: WHEN katalog biegów ma raport `trigger: probe` z bieżącej nocy, `node tools/drift-probe-summary.mjs tonight` shall wypisać `ranTonight: true` z jego `runId` i zakończyć się kodem 0.
- R6: WHEN ostatnia noc podsumowania ma `drift` albo `error`, the tool shall zapisać `last-alert.txt` obok `summary.json` i zawołać szew powiadomienia raz; WHEN ma `pass`, it shall nie zrobić żadnej z tych dwóch rzeczy.
- R6: WHEN noc w oknie nie ma raportu sondy, `summary.json` shall mieć dla niej `outcome: "missed"` i `runId: null`.
- R4: WHILE narzędzie biegnie, it shall nie zmienić żadnego pliku w katalogu biegów (treść i `mtime` bez zmiany).
- Wspólny `verify` epiki: WHEN bramka biegnie na gałęzi, it shall skończyć się `GATE PASS` z `MAP ... gap=<n>` bez wzrostu `gap`, a `inventory\node.jsonl` shall mieć wiersze `tools/drift-probe-summary.test.mjs#...` z `PASS`; `git status` po testach shall pokazać tylko pliki tego ticketu.

## Implementation Notes

- Dev attempt 1, ran on ALDER (board `B760 Pro RS/D4`, host `ALDER`), base `245e44e82d961986580a9d411f9797e6f7dab960`. Code commit `560f6d96297bc9d7eccaebe1a85479200c0781a3` (files below); the review patches are in the commit that follows it.
- Files: `tools/drift-probe-summary.mjs` (module and CLI), `tools/drift-probe-summary.d.mts` (types), `tools/drift-probe-summary.test.mjs` (one test per matrix row, named by the row ID), `tools/drift-probe.config.json` (`{ "windowStart": "", "windowEnd": "", "nights": 7 }`).
- Decisions (auto): `tonightReport` is exported as well (the first probe report of the current night): `tonight` needs its `runId`. `normalizeNights`, `ToolError`, `TOAST_SCRIPT`, `CONFIG_PATH` are exported for tests and types. `--out` may not lie in the runs folder (error `bad-argument`): the tool never writes into the folder of the runs. A report with no `runId` takes the name of its folder.
- Tests call `toastSink` only with a fake `spawn` and a `platform`: no process starts and no toast shows. The script text of the toast was parsed once with the Windows PowerShell 5.1 parser (`[System.Management.Automation.Language.Parser]::ParseInput`, 0 errors); it was not run.
- 7.7 consumer: `node tools/drift-probe-summary.mjs tonight [--config <file>] [--runs <dir>]` prints one JSON line `{ "result": "done", "ranTonight": <bool>, "runId": <string|null> }`, exit 0; exit 2 `{ "result": "refused", "reason": "no-window" }`; exit 1 `{ "result": "error", "reason", "detail" }`. Outside the window `ranTonight` is false. A second run in a night is `could-not-run busy` (7.7); the summary takes the first report of the night. 7.7 adds `allowLocked` to `tools/drift-probe.config.json`: the reader ignores unknown keys. `tickets.py note epic-nocna-sonda-dryfu 7 "..."` was refused (`store is nimbalyst: add the note through the store, not this script`); the line goes under `Open` in the handoff.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 41 findings — high 0, medium 5, low 32, false 3, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind 1: a toast that fails is never tried again, because `last-alert.txt` is written before the sink — the plan decided this (Design Notes: the same text gives no second toast; matrix R6-A3 and R6-A4); the failure shows in `toast` of the CLI output, and a retry needs a new state of delivery; named as a follow-up under `Open`.
  - `[low]` `[reject]` Blind 2: only the last night alerts — the intent says so (ticket: "ostatnia noc listy"; R6-A1); `summary.json` holds every night for the Program Lead.
  - `[low]` `[reject]` Blind 3: a corrupt report makes the night `missed` and `tonight` false — the plan decides `unreadable` is "not a night result" (Design Notes, `readProbeReports`); `report.ps1` writes `report.json` through a temp file and a rename, so a half-written report does not occur.
  - `[low]` `[reject]` Blind 4: a probe report outside every window belongs to no night — decided in the plan (Design Notes) and in R4-T5; Task Scheduler fires at or after its trigger time.
  - `[low]` `[reject]` Blind 5: `tonight` cannot tell "outside the window" from "not run yet" — the plan leaves what to do outside the window to 7.7 (Design Notes, first decision).
  - `[medium]` `[patch]` Blind 6: `tonight` fails on a bad `nights` it does not use — real: `run()` called `normalizeNights` for both commands. Patched: the call moved into the `summary` branch; test added in "R4-T1: the tonight command does not read nights".
  - `[false]` `[reject]` Blind 7: the contract with 7.7 is assumed — `trigger: probe` is in `tools/live-run/report.ps1` (`probe` trigger rule) and the item id and results are in the 7.7 entry of `tickets.toml`, which the Code Map cites; both ends are fixed in text.
  - `[low]` `[patch]` Blind 8: `runId` can become the text `"null"` — real only for a direct call with a report that has no `runId`. Patched with `runIdOf` (null); test in "R4-T1: the tonight command does not read nights".
  - `[low]` `[reject]` Blind 9: the network check is a text lint — the plan defines the check on the text of the source with a fixed list of patterns (C1, C1-N1); a wider list is not in the intent.
  - `[low]` `[reject]` Blind 10: the toast path is not verified — the live toast is `not-applicable` by the plan (live checks off); the script text was parsed with the 5.1 parser (0 errors, see Implementation Notes).
  - `[medium]` `[patch]` Blind 11: a test depends on the empty shipped config — real: 7.9 writes the window and the test would fail the gate. Patched: the CLI test of R4-T6 uses its own config; the shipped file is checked for its keys only.
  - `[low]` `[patch]` Blind 12: a part of R6-A4 asserts nothing about `toast` — patched: the second run asserts `alert: same`, `toast: none` and a sink that fails if called.
  - `[low]` `[reject]` Blind 13: no test for a change of the clock, for the boundaries, for the BOM — no defect named; the plan limits the dates to a month with no change (matrix intro); `nightAt` already has the start and end boundaries in R4-T5.
  - `[low]` `[patch]` Blind 14: the `--out` guard — the `..` prefix of a name counted as inside: patched (`rel === '..'` or `..` + separator), test "a folder whose name starts with two dots"; the junction case of an `--out` that does not exist yet is not patched (see Edge 7).
  - `[low]` `[reject]` Blind 15: `renameSync` can fail when a reader holds `summary.json` — no reader is named; the plan chose the atomic rename.
  - `[low]` `[reject]` Blind 16: `unreadable` and a missing runs folder do not change the exit code — R4-F1 says code 0 and `unreadable` in the output.
  - `[false]` `[reject]` Blind 17: nothing runs the tool or its test — `tools/run-all-check-selftests.ps1` runs each `tools/*.test.mjs` (Code Map); the registration of the task is 7.8 and the call is 7.7 (Boundaries, Never).
  - `[low]` `[reject]` Blind 18: repeated parse, loose input handling — no wrong result shown; a `runId` of a report is local data of the same machine.
  - `[low]` `[reject]` Blind 19: type file differs from the code for `main` and `parseWindow` — the types are stricter than the code; no consumer breaks.
  - `[low]` `[reject]` Edge 1: a runs folder that cannot be read for another cause than a missing folder looks like "all missed" — a permission error on the own `%LOCALAPPDATA%` folder is not reachable in practice; the fix adds an error reason.
  - `[low]` `[reject]` Edge 2: `tonight` drops `unreadable` — same as Blind 3.
  - `[low]` `[reject]` Edge 3: a night with a corrupt probe report shows `missed` — same as Blind 3.
  - `[low]` `[reject]` Edge 4: a `drift` hidden by a later night — same as Blind 2.
  - `[low]` `[reject]` Edge 5: a failed toast is not tried again — same as Blind 1.
  - `[medium]` `[patch]` Edge 6: `tonight` reads `nights` — same root cause as Blind 6; patched together.
  - `[maybe-false]` `[reject]` Edge 7: the `--out` guard resolves a path that does not exist yet without its real ancestor — if true, `low` (a junction as `--out` inside the runs folder); not reachable with the default paths; rejected as `low`.
  - `[low]` `[patch]` Edge 8: the `..` prefix in the `--out` guard — same as Blind 14; patched.
  - `[low]` `[patch]` Edge 9: `runId` as the text `"null"` — same as Blind 8; patched.
  - `[low]` `[reject]` Edge 10: two `drift-probe` items or a green item in a red report — the report writer gives one item per id; no case shown.
  - `[low]` `[reject]` Edge 11: a probe that is still running shows `missed` — the summary runs after the run (7.7); the night in progress is not listed.
  - `[low]` `[reject]` Edge 12: a long `runId` text in the alert — the runs are local files of the same user; `readProbeReports` keeps the report's own id.
  - `[low]` `[reject]` Edge 13: a write error shows as `internal` — still code 1 with a detail; no wrong result.
  - `[low]` `[reject]` Edge 14: a `pass` item wins over the verdict of the report — same as Edge 10.
  - `[low]` `[reject]` Edge 15: a night with only an unreadable report is `missed` — same as Blind 3.
  - `[medium]` `[patch]` Verification gap 1: a different alert over an existing `last-alert.txt` is untested — real: a dedupe that only checks the file would pass every test. Patched: test "R6-A3: a different alert over an existing last-alert.txt is new".
  - `[low]` `[patch]` Intent 1: the process surface of the CLI is tested only for the refusal and the bad argument — patched: a `spawnSync` run of `tonight` with output of one JSON line and code 0.
  - `[low]` `[reject]` Intent 2: the default sink is never run — the plan forbids a real toast in a test (Boundaries); `toastSink` is tested with a fake `spawn`.
  - `[medium]` `[patch]` Intent 3: the no-window CLI test depends on the shipped config — same as Blind 11; patched.
  - `[low]` `[reject]` Intent 4: a probe report with a bad `startedAt` is skipped, not listed in `unreadable` — the plan says so (Design Notes, `readProbeReports`).
  - `[low]` `[reject]` Intent 5: `last-alert.txt` stays when the last night is fine — the plan keeps the file as the dedupe record; it is not a state of the night.
  - `[false]` `[reject]` Intent 6: the whole-gate criterion is not exercised by the diff — the gate run in `## Verification` is that check; no defect in the code.

## Design Notes

**Okno i noc.** `parseWindow({ windowStart, windowEnd })`: `HH:mm` (00–23, 00–59). Pusty tekst, `null` albo brak klucza rzuca `WindowError('no-window')`; zły format albo `start == end` rzuca `WindowError('bad-window')`. Noc daty D: `start` = D o `windowStart` (czas lokalny), `end` = D o `windowEnd`, plus 1 dzień, gdy `windowEnd < windowStart`. Raport należy do nocy, gdy `start <= startedAt < end`. `date` nocy = lokalna data `start` (`YYYY-MM-DD`). Bieżąca noc = noc dnia dziś albo wczoraj, która zawiera `now`; poza oknem jej nie ma.

**Sygnatury** (nazwy z ticketu; `window` to obiekt config `{ windowStart, windowEnd }`, parsowany w funkcji, więc brak okna rzuca w każdej z nich; `reports` to obiekty `report.json`, `now` to `Date`):
- `alreadyRanTonight(reports, now, window) -> boolean`
- `summarize(reports, now, window, nights = 7) -> [{ date, start, end, outcome, reason, runId }]` (od najstarszej nocy)
- `nightAt(instant, window) -> { date, start, end } | null` (noc, która zawiera chwilę)
- `probeOutcome(report) -> { outcome, reason }`
- `main({ argv, env = process.env, now = new Date(), sink = toastSink }) -> { code, output }` (CLI woła `main` i wypisuje `output` jako JSON)

**Decyzje (2026-12-22 (auto)):**
- `alreadyRanTonight` liczy każdy raport `probe` bieżącej nocy, także `could-not-run` (AD-23: „raport sondy tej nocy już jest”). Poza oknem daje `false`: co zrobić z biegiem poza oknem, ustala 7.7.
- Wynik nocy bierze najwcześniejszy raport nocy (pierwszy bieg); późniejsze to odmowy drugiego biegu (7.7: `could-not-run busy`) i nie zmieniają wyniku.
- Noc w toku bez raportu nie jest na liście (nie ma szóstego wyniku `pending`); noc w toku z raportem jest. Lista ma `nights` nocy, od najstarszej.
- Raport `probe` poza każdym oknem nie należy do żadnej nocy. `nights` pusty albo `null` daje 7; poza 1–90 daje błąd `bad-config`.
- Alert dotyczy tylko ostatniej nocy listy, tylko `drift` i `error` (ticket). Ten sam tekst w `last-alert.txt` nie daje drugiego toastu. `missed` nie daje alertu: Program Lead widzi go w `summary.json`.

**`probeOutcome(report)`** (pozycja `id === 'drift-probe'`, mapowanie 7.7):

```js
// item.result 'pass' -> 'pass'; 'fail' + reason 'drift' -> 'drift'; 'fail' + other reason -> 'error'
// 'could-not-run' -> 'could-not-run' (reason kept); any other result -> 'error'
// no item: verdict 'could-not-run' -> 'could-not-run'; else 'error' (never 'pass' without the item)
```

**`summary.json`** (atomowo: plik tymczasowy w tym samym katalogu, potem `renameSync`):

```json
{ "schemaVersion": 1, "generatedAt": "2026-12-22T05:00:00.000Z",
  "window": { "start": "01:00", "end": "04:00" }, "unreadable": [],
  "nights": [ { "date": "2026-12-21", "start": "...Z", "end": "...Z", "outcome": "missed", "reason": null, "runId": null } ] }
```

**Alert.** `alertText` = jedno zdanie po angielsku (wyjście skryptu: `code = English`), np. `MediaStation drift probe: drift in run 20261222T010500Z-a1b2c3 (night 2026-12-22).` Bez tytułów, profili i adresów. Kolejność: `summary.json`, potem `last-alert.txt`, potem `sink`. Wyjątek `sink` daje `toast: 'failed'`, nie zmienia kodu wyjścia.

**`toastSink`** (domyślny szew, tylko CLI): `spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-Command', TOAST_SCRIPT], { env: { ...env, MS_DRIFT_ALERT: text }, windowsHide: true, timeout: 30_000 })`. Windows PowerShell 5.1, bo projekcja WinRT `Windows.UI.Notifications` nie działa w pwsh 7. Skrypt: `[Environment]::UserInteractive` fałsz → kod 3 (`no-desktop`); typy `[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]`, szablon `ToastText02`, tekst z `MS_DRIFT_ALERT` (zmienna środowiska, nie argument: bez wstrzyknięcia), `CreateToastNotifier` z AUMID Windows PowerShell; kod 0 → `shown`, 3 → `no-desktop`, inny → `failed`. Poza `win32`: `no-desktop` bez procesu.

**CLI** (jeden obiekt JSON na stdout):
- `node tools/drift-probe-summary.mjs summary [--config <plik>] [--runs <katalog>] [--out <katalog>]` → `{ result: 'done', nights, alert: 'new'|'same'|'none', toast: 'shown'|'no-desktop'|'failed'|'none', summaryPath, unreadable }`.
- `node tools/drift-probe-summary.mjs tonight [--config <plik>] [--runs <katalog>]` → `{ result: 'done', ranTonight, runId }`.
- Domyślnie: `--config` = `tools/drift-probe.config.json` obok narzędzia; `--runs` = `%LOCALAPPDATA%\MediaStation\live-runs`; `--out` = `%LOCALAPPDATA%\MediaStation\drift-probe`. Brak `LOCALAPPDATA` bez `--runs`/`--out`: błąd.
- Kody: 0 `done`; 2 `refused` (`no-window`); 1 `error` (zły argument, `bad-window`, `bad-config`, nieczytelny config, brak `LOCALAPPDATA`) z `{ result: 'error', reason, detail }`.

`readProbeReports(runsDir)`: foldery o nazwie `runId`, plik `report.json`; zły JSON albo brak pliku przy folderze biegu → nazwa folderu w `unreadable` (nie wynik nocy); `trigger !== 'probe'` albo zły `startedAt` → pominięty. Nie czyta folderu `tree`.

## Verification

**Commands:**
- `node --test tools/drift-probe-summary.test.mjs` -- expected: exit 0, każdy wiersz macierzy ma test, 0 `skip`/`todo`; cały wynik do pliku logu z briefu dev.
- `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-summary.d.mts` -- expected: exit 0.
- `node tools/drift-probe-summary.mjs summary --runs <temp> --out <temp>` na config repo (okno puste) -- expected: `{"result":"refused","reason":"no-window"}`, kod 2, katalog `<temp>` bez `summary.json`.
- `git status --short` po testach -- expected: tylko pliki tego ticketu.
- `tools/run-gates.ps1` w tle, limit czasu ≥ 45 min, cały log do pliku z briefu dev -- expected: `GATE PASS`, `MAP ... gap=<n>` bez wzrostu `gap`, w `inventory\node.jsonl` wiersze `tools/drift-probe-summary.test.mjs#…` z `PASS`. Bramka biegnie `dotnet test --filter "Category!=Desktop"` i `check-checks-module.ps1 -NoDesktop`.

**Record of the dev run** (ran on ALDER, board `B760 Pro RS/D4`; the logs are in `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):
- `node --test tools/drift-probe-summary.test.mjs`, run 1 on `560f6d96`: exit 1, log `7.6-dev-test-1.log`, red test `R6-A4: a sink that throws gives toast failed, code 0, and both files are written` (my test used a `now` on a night with no report; the test was wrong, not the code).
- the same, run 2 after the test fix: exit 0, 23 tests, 0 skip, 0 todo, log `7.6-dev-test-2.log`.
- the same, run 3 on the tree of the review patches: exit 0, 26 tests, log `7.6-dev-test-3.log`. Run 4 on `613ab86c55912e3f8c7bf32313a2e31307f9465c`: exit 0, 26 pass, 0 fail, 0 skip, 0 todo, log `7.6-dev-test-4.log`.
- `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-summary.d.mts` on `613ab86c`: exit 0.
- `node tools/drift-probe-summary.mjs summary --runs <temp>/runs --out <temp>/out` (config of the repo, empty window) on `613ab86c`: stdout `{"result":"refused","reason":"no-window"}`, exit 2, the temp folder stayed empty.
- `git status --short` after the tests on `613ab86c`: empty (no file outside the commits).
- the toast script text parsed with the Windows PowerShell 5.1 parser: 0 errors (parse only, not run).
- `tools/run-gates.ps1` in the background, on `613ab86c55912e3f8c7bf32313a2e31307f9465c`, exit 0, log `7.6-dev-gate-1.log`, time in seconds: not recorded (the log has no timing line). (A first start waited for the gate mutex that another gate run held and was stopped before any step; this run is the only one that ran steps.) Last line `GATE PASS`. `MAP covered=33 live-only=252 gap=0`. `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=280 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`. `inventory\node.jsonl` has 26 rows `tools/drift-probe-summary.test.mjs#...`, all `PASS`.

**Live (not-applicable: live checks off):**
- Prawdziwy toast Windows na pulpicie ALDER z `toastSink` (zadanie planisty w sesji użytkownika) -- `not-applicable`, powód `live checks off`; żaden test nie pokazuje toastu.
- Podsumowanie na prawdziwym `report.json` biegu `-Trigger probe` (7.7, `live_run = true`) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

- Summary: the tool `tools/drift-probe-summary.mjs` (module and CLI `summary` and `tonight`) gives one probe run per night (`alreadyRanTonight`, `tonightReport`), the outcome of a night from the `drift-probe` item (`probeOutcome`: only an item with `pass` gives `pass`), `missed` with `runId: null` for a night with no probe report, `summary.json` (UTC, atomic) and, for `drift` or `error` on the last night, `last-alert.txt` and one call of the sink (default: a Windows toast from Windows PowerShell 5.1, the text in `MS_DRIFT_ALERT`). No window gives `refused` `no-window`, exit 2, and no file. The tool only reads the folder of the runs and has no network call (C1-N1 checks the text).
- Files changed: `tools/drift-probe-summary.mjs` (module and CLI), `tools/drift-probe-summary.d.mts` (types), `tools/drift-probe-summary.test.mjs` (26 tests: one per matrix row, the name starts with the row ID, with the negative cases), `tools/drift-probe.config.json` (empty window, `nights` 7), and this plan. Commits: `560f6d96297bc9d7eccaebe1a85479200c0781a3` (code), `613ab86c55912e3f8c7bf32313a2e31307f9465c` (review patches and the triage log).
- Review (`thorough`, 4 lenses): 41 findings — high 0, medium 5, low 32, false 3, maybe-false 1. Patched: `tonight` read `nights` (the call moved into `summary`), the `runId` text "null" (now null), the `..` prefix in the `--out` guard, the CLI test tied to the empty shipped config (own config now), the no-op assertion of R6-A4, a test of a new alert over an old `last-alert.txt`, a process-level test of `tonight`. Deferred: none. Rejected: 31 rows, each with its reason in `## Review Triage Log`. The main one: a toast that fails is not tried again (the plan decides that the same text gives no second toast); it goes under `Open` of the handoff.
- Follow-up review recommended: `false` (no `high` patched; the patches were a moved call, a test config and tests).
- Verification: see `## Verification` (each command, exit code and commit; `GATE PASS`, `gap=0`).
- Residual risks: the real toast was never shown (live check off); `last-alert.txt` marks an alert as done even when the toast failed; the window is empty until 7.9, so the tool refuses until then.
