---
title: 'Podsumowanie sondy: jeden bieg na noc, noc bez raportu to missed, powiadomienie lokalne'
type: feature
ticket: '6'
created: '2026-12-22'
status: ready-for-dev
baseline_revision: '245e44e82d961986580a9d411f9797e6f7dab960'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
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
- [ ] `tools/drift-probe.config.json` -- nowy plik: `{ "windowStart": "", "windowEnd": "", "nights": 7 }` (UTF-8 bez BOM, `\n`) -- okno puste do pomiaru (7.9); `nights` 7 = retencja 7 zrzutów (AD-23). 7.7 doda `allowLocked`, więc czytnik przyjmuje nieznane klucze.
- [ ] `tools/drift-probe-summary.mjs` -- nowy moduł i CLI wg Design Notes: `parseWindow`, `WindowError`, `nightAt`, `alreadyRanTonight`, `probeOutcome`, `summarize`, `alertText`, `readProbeReports`, `writeSummary`, `toastSink`, `NETWORK_PATTERNS`, `findNetworkCalls`, `main` -- jedna noc na bieg (7.7), `missed`, powiadomienie lokalne.
- [ ] `tools/drift-probe-summary.d.mts` -- typy eksportów, jak `tools/drift-probe-screens.d.mts` -- moduł `.mjs` z typami dla konsumentów TypeScript.
- [ ] `tools/drift-probe-summary.test.mjs` -- jeden test na każdy wiersz macierzy (nazwa testu zaczyna się od ID wiersza), w tym przypadki ujemne; CLI przez `spawnSync(process.execPath, [tool, ...])` tylko dla R4-T6 (kod 2) i kodu 1 przy złym argumencie; reszta przez `main({ argv, env, now, sink })` -- verify (1)–(5) ticketu, przypadek ujemny na każdy przypadek (verify epiki).
- [ ] Plan, `## Implementation Notes` -- zapisać kształt CLI `tonight` dla 7.7 i spróbować `tickets.py note epic-nocna-sonda-dryfu 7 "..."`; przy odmowie (`store is nimbalyst`, jak w 7.4) linia idzie pod `Open` w handoffie -- 7.7 jest konsumentem.

**Acceptance Criteria:**
- R4: WHEN `tools/drift-probe.config.json` ma puste okno, `node tools/drift-probe-summary.mjs summary` shall wypisać `{"result":"refused","reason":"no-window"}`, zakończyć się kodem 2 i nie utworzyć `summary.json`.
- R4: WHEN katalog biegów ma raport `trigger: probe` z bieżącej nocy, `node tools/drift-probe-summary.mjs tonight` shall wypisać `ranTonight: true` z jego `runId` i zakończyć się kodem 0.
- R6: WHEN ostatnia noc podsumowania ma `drift` albo `error`, the tool shall zapisać `last-alert.txt` obok `summary.json` i zawołać szew powiadomienia raz; WHEN ma `pass`, it shall nie zrobić żadnej z tych dwóch rzeczy.
- R6: WHEN noc w oknie nie ma raportu sondy, `summary.json` shall mieć dla niej `outcome: "missed"` i `runId: null`.
- R4: WHILE narzędzie biegnie, it shall nie zmienić żadnego pliku w katalogu biegów (treść i `mtime` bez zmiany).
- Wspólny `verify` epiki: WHEN bramka biegnie na gałęzi, it shall skończyć się `GATE PASS` z `MAP ... gap=<n>` bez wzrostu `gap`, a `inventory\node.jsonl` shall mieć wiersze `tools/drift-probe-summary.test.mjs#...` z `PASS`; `git status` po testach shall pokazać tylko pliki tego ticketu.

## Implementation Notes

## Plan Change Log

## Review Triage Log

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

**Live (not-applicable: live checks off):**
- Prawdziwy toast Windows na pulpicie ALDER z `toastSink` (zadanie planisty w sesji użytkownika) -- `not-applicable`, powód `live checks off`; żaden test nie pokazuje toastu.
- Podsumowanie na prawdziwym `report.json` biegu `-Trigger probe` (7.7, `live_run = true`) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev

Etap planu (`bmad-build-auto 7.6 full. Halt after planning.`), ran on ALDER, baza `245e44e82d961986580a9d411f9797e6f7dab960`. Route `full` (pinned), risk `medium` (z ticketu; badanie nie podniosło). Bez kodu i bez testów w tym etapie. Decyzje (auto) planu: Design Notes, „Decyzje (2026-12-22 (auto))”.
