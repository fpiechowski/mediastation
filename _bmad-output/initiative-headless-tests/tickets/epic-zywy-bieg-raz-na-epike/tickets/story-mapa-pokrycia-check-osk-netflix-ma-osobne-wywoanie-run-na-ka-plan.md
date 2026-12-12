---
title: 'Mapa pokrycia: check-osk-netflix ma osobne wywołanie run na każdy scenariusz -Target (DW-449)'
type: chore
ticket: '5'
created: '2026-12-12'
status: built
baseline_revision: 'a6053c69e25fc021004246e98533aa6ea62dbe94'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Wszystkie 38 pozycji `check-osk-netflix#*` w `tools/coverage-map.json` mają `run` = `tools/check-osk-netflix.ps1` (bez parametrów). Ten bieg wybiera tylko scenariusz `-Target web`, więc żywy bieg (wpis 6, AD-22 „Jeden bieg na wywołanie”) nie uruchomi scenariuszy `foreground` i `moonlight`, a ich 21 pozycji dostanie linię `not-selected`, czyli błąd mapy (DW-449).

**Approach:** Każda pozycja osk dostaje `run` z wywołaniem swojego scenariusza (trzy wartości, każda użyta). Test mapy dostaje regułę, która w bramce sprawdza zgodność `run` pozycji osk ze scenariuszem jej kroku, z przypadkiem ujemnym `F1` z `run` scenariusza `web` (verify (2)).

## Boundaries & Constraints

**Always:**
- Podział kroków na scenariusze jest regułą `Get-OskStepResults` (`tools/check-osk-netflix.ps1:396`, zmienna `$own`, porównanie z wielkością liter): krok z `^F` to `foreground`, krok z `^M` to `moonlight`, każdy inny krok to `web`. Scenariusze są rozłączne (sprawdzone na bazie: 17 kroków `web`, 10 `F*`, 11 `M*`), więc żadna pozycja nie dostaje listy; `run` każdej pozycji osk to tekst.
- Trzy wywołania, dosłownie: `tools/check-osk-netflix.ps1 -Target web`, `tools/check-osk-netflix.ps1 -Target foreground`, `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight`.
- W `tools/coverage-map.json` zmienia się tylko linia `"run"` 38 pozycji osk. Bez zmiany kolejności, wcięć, CRLF, kodowania (ASCII bez BOM), `reason` i `status`. `git diff --numstat` pliku: `38 38`.
- Nowa reguła testu mapy porównuje ordynalnie, działa w Windows PowerShell 5.1 i w PowerShell 7, a plik `tools/test-coverage-map.ps1` zostaje ASCII bez BOM (`CoverageMapTestScriptTests` to sprawdza). `tools/coverage-map.schema.md` zostaje ASCII bez BOM.
- Linia reguły nie powstaje dla wywołania, które ma już linię reguły prefiksu albo `Get-ItemProblems` (jedna przyczyna, jedna linia).
- Scal `master` do gałęzi przed bramką (Recheck ticketu: epic 5 i 6.2 zmieniają inne pozycje mapy).

**Never:**
- Nie zmieniaj `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`, modułu `tools/MediaStation.Checks.psm1`, `tools/run-gates.ps1` ani żadnego checku. Brak nowego kroku bramki.
- Nie zmieniaj pozycji innych checków w mapie, w szczególności `check-netflix-dpad`, `check-audio-tiles`, `check-smoke` (ticket 6.2 biegnie obok) i `check-home-s10`.
- Nie dodawaj reguły scenariusza dla `check-audio-tiles` ani `check-home-s10` (ich ocena to wpis 6); tylko zapisz ich wartości `run` w planie.
- Nie podnoś `schemaVersion` (reguła dla jednego checku to nowe zdanie reguły; czytelnicy mapy czytają ją bez zmian, wiersz `schemaVersion` schematu).
- Nie uruchamiaj żywych checków, aplikacji MediaStation (strażnik 5.10 porównuje prawdziwe korzenie) ani Edge z oknem. Testy .NET tylko z `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

Przypadki self-testu `tools/test-coverage-map.ps1 -SelfTest`, `Kind = 'copy'` (kopia mapy repo po zmianie danych). `<web>`, `<fg>`, `<ml>` to trzy wywołania z Boundaries. Tekst reguły: `run must select the scenario of the step: <call>` (tekst) i `run element <n> must select the scenario of the step: <call>` (lista).

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| mapa repo | 38 pozycji osk z `run` swojego scenariusza | krok `coverage-map` bramki (z inwentarzem biegu): bez linii `FAIL`, `MAP covered=33 live-only=252 gap=0`; przypadki pozytywne self-testu (kopia mapy repo) mają `MAPTEST PASS` | — |
| `osk-run-web-on-foreground-step` | `check-osk-netflix#F1`, `run = '<web>'` | `FAIL check-osk-netflix#F1: run must select the scenario of the step: <fg>`, kod 1 (verify (2)) | — |
| `osk-run-without-target` | `check-osk-netflix#1`, `run = 'tools/check-osk-netflix.ps1'` | `FAIL check-osk-netflix#1: run must select the scenario of the step: <web>`, kod 1 (stan bazy jest czerwony) | — |
| `osk-run-foreground-on-moonlight-step` | `check-osk-netflix#M1`, `run = '<fg>'` | `FAIL check-osk-netflix#M1: run must select the scenario of the step: <ml>`, kod 1 | — |
| `osk-run-moonlight-on-web-frame-step` | `check-osk-netflix#cleanup`, `run = '<ml>'` | `FAIL check-osk-netflix#cleanup: ...: <web>`, kod 1 | — |
| `osk-run-extra-parameter` | `check-osk-netflix#1`, `run = '<web> -StrictKnownRed'` | `FAIL check-osk-netflix#1: ...: <web>`, kod 1 (wywołanie równe, nie prefiks) | — |
| `osk-run-list-own-call` | `check-osk-netflix#F1`, `run = @('<fg>')` | `MAPTEST PASS`, kod 0 | — |
| `osk-run-list-two-scenarios` | `check-osk-netflix#F1`, `run = @('<fg>', '<web>')` | `FAIL check-osk-netflix#F1: run element 2 must select the scenario of the step: <fg>`, kod 1; brak linii dla elementu 1 | — |
| `osk-run-list-other-check` | `check-osk-netflix#F1`, `run = @('<fg>', 'tools/check-log-append.ps1')` | tylko `FAIL ...: run element 2 must start with tools/check-osk-netflix.ps1` (reguła prefiksu), bez linii `must select` | — |
| `osk-run-other-check` | `check-osk-netflix#F1`, `run = 'tools/check-log-append.ps1'` | tylko `FAIL check-osk-netflix#F1: run must start with tools/check-osk-netflix.ps1`, bez linii `must select` | — |
| istniejące przypadki `run-*` i reszta self-testu | bez zmian | te same wyniki co na bazie (reguła dotyczy tylko pozycji `check-osk-netflix#<krok>`) | — |

</intent-contract>

## Code Map

- `tools/check-osk-netflix.ps1:260` -- `$Steps` (38 kroków) i `:261` `$OskScenario` (wybór scenariusza z `-Target` i `-ForegroundApp`; `-Target` domyślnie `web`, `-ForegroundApp` domyślnie `notepad`, `:229-230`). `:396` -- reguła `$own` w `Get-OskStepResults`: źródło podziału kroków. `:248-251` -- `-ForegroundApp moonlight` bez `-Target foreground` kończy bieg (`VERDICT not applicable`), więc wywołanie `moonlight` musi mieć oba parametry. Tylko do odczytu.
- `tools/coverage-map.json:1416-1642` -- 38 pozycji `check-osk-netflix#*` (`live-only`, pola `id,status,reason,run`), każda z linią `"run": "tools/check-osk-netflix.ps1"`. Plik CRLF, ASCII. Zmień tylko te linie, tekstowo (np. skrypt, który idzie po liniach, pamięta ostatnie `"id"` pozycji osk i zamienia jej linię `"run"`); nie zapisuj mapy przez `ConvertTo-Json` (zmieniłby format całego pliku).
- `tools/test-coverage-map.ps1:104` -- `$checkItemPattern` (`Matches[1]` = check, `Matches[2]` = krok). `:1011-1028` -- reguła prefiksu `run` dla tekstu i dla listy (licznik `$callPosition`, `Test-IsText` z `:131`). Nowa reguła wchodzi tu, po regule prefiksu i tylko dla wywołań, które ją przeszły: dla pozycji `check-osk-netflix#<krok>` wywołanie musi być równe (ordynalnie) wywołaniu scenariusza kroku. Zapamiętaj krok przed kolejnym `-cmatch` (zmienna `$Matches` się nadpisuje). Tabelę scenariuszy trzymaj w jednym miejscu na górze skryptu (obok wzorców z `:104-127`), z komentarzem, że powtarza regułę `$own` z `Get-OskStepResults`.
- `tools/test-coverage-map.ps1:11-18` -- pomoc skryptu (reguły pozycji): dopisz jedno zdanie o regule scenariusza osk.
- `tools/test-coverage-map.ps1:1331-1345` -- przypadki `run-list-*` z 6.4 (wzór: `Name`, `Text`, `Kind = 'copy'`, `Change` z `& $itemOf $m '<id>'`, `Code`, `Fail` albo `Has`/`NoFail`). Nowe przypadki dopisz po nich. Pętla przypadków (`:1528-1551`) nie ma pola „brak tekstu”: `Fail` sprawdza, że każda pozycja z listy ma linię z `Text` i że nie ma linii `FAIL` innej pozycji, a `Has` sprawdza początek linii. Przypadki z „tylko” i „brak linii dla elementu 1” w I/O Matrix dostają więc `Has = @('MAPTEST FAIL: 1 problems')` obok `Text` i `Fail`: jedna linia problemu w raporcie dowodzi braku drugiej. Bez zmiany pętli przypadków.
- `tools/coverage-map.schema.md:31` -- wiersz `run`: dopisz zdanie o regule scenariusza `check-osk-netflix` i tekst jej linii `FAIL`. Pomoc skryptu mówi, że teksty linii są w schemacie.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs:22` -- `MinimumCases = 142` (dziś 155 przypadków). Bez zmian; test uruchamia self-test w 5.1 i 7 oraz bieg na mapie repo i sprawdza ASCII skryptu.
- Czytelnicy pola `run` (grep 6.4 na bazie 6.4): tylko `tools/test-coverage-map.ps1`. Pozostałe pliki, które nazywają `coverage-map.json` (checki, `tools/run-gates.ps1`, `tools/check-netflix-dpad/verdict.ps1`), nie czytają `run` osk. Builder powtarza grep (`\.run\b`) na końcowym commicie i zapisuje wynik.
- Stan `check-audio-tiles` i `check-home-s10` w mapie na bazie `a6053c69`: `check-audio-tiles` ma dwie wartości `run`: `tools/check-audio-tiles.ps1` (`install`, `start`, `home`, `moonlight`, `web`, `end`, `isolation`) i `tools/check-audio-tiles.ps1 -CrashRecovery` (`K`, `D`, `T`); ticket mówi „trzy”, ale wymienia dwie, i mapa ma dwie. `check-home-s10` ma trzy: `tools/check-home-s10.ps1` (`s10-edge`, `s10-moonlight`, `s10-desktop`, każda z `needsPerson: true`), `tools/check-home-s10.ps1 -InjectHome` (`s10-shell-hung`, `s10-shell-top`), `tools/check-home-s10.ps1 -Restore` (cztery `restore-*`). Builder sprawdza to na końcowym commicie (po scaleniu `master`) i zapisuje w Implementation Notes.

## Tasks & Acceptance

**Execution:**
- [x] `tools/coverage-map.json` -- zamień linię `"run"` każdej z 38 pozycji `check-osk-netflix#*` na wywołanie scenariusza jej kroku (reguła `$own`; trzy wywołania z Boundaries). Tylko te linie. -- DW-449, AD-22.
- [x] `tools/test-coverage-map.ps1` -- reguła scenariusza osk po regule prefiksu (tekst i każdy element listy, numer elementu od 1), tabela scenariuszy na górze, zdanie w pomocy; przypadki self-testu z I/O Matrix (9 nowych, każdy przypadek ujemny z `Has = @('MAPTEST FAIL: 1 problems')`). Sprawdź mutacją, że `osk-run-web-on-foreground-step` jest czerwony bez reguły (wyłącz regułę w kopii roboczej, uruchom self-test, przywróć) i zapisz wynik w Implementation Notes. -- verify (2): zgodność kroku ze scenariuszem w bramce, bez czekania na żywy bieg.
- [x] `tools/coverage-map.schema.md` -- wiersz `run`: reguła scenariusza `check-osk-netflix` i teksty linii `FAIL`. ASCII bez BOM. -- teksty linii testu mapy są w schemacie.
- [x] Plan (ten plik), `## Implementation Notes` -- lista pozycja osk → `run` (38 wierszy, z liczbą pozycji na każde wywołanie), stan `check-audio-tiles` i `check-home-s10` (Code Map), grep czytelników `run`, linia `MAP`, wynik bramki z czasem. -- verify (1) i (3).

**Acceptance Criteria:**
- Given gałąź po zmianie, when czytasz mapę (`ConvertFrom-Json`), then każda z 38 pozycji osk ma `run` równe wywołaniu scenariusza swojego kroku, a zbiór wartości `run` pozycji osk ma dokładnie trzy elementy, każdy użyty (17 `web`, 10 `foreground`, 11 `moonlight`).
- Given self-test testu mapy w Windows PowerShell 5.1 i w PowerShell 7, when biegnie, then każdy przypadek z I/O Matrix ma `PASS`, ostatnia linia to `SELFTEST PASS: <n> cases` z `n` = 164 (155 na bazie + 9; po scaleniu `master`: liczba przypadków scalonego `master` + 9), kod 0.
- Given bramka (`tools/run-gates.ps1`) na gałęzi po scaleniu `master`, when biegnie, then ostatnia linia to `GATE PASS` i linia `MAP covered=33 live-only=252 gap=0` (te same liczby co na bazie; jeśli `master` je zmienił, te same co na scalonym `master`).
- Given `git diff --numstat a6053c69e25fc021004246e98533aa6ea62dbe94 -- tools/coverage-map.json` przed scaleniem `master`, when biegnie, then wynik to `38 38`.

## Implementation Notes

Dev, bmad-build-auto, route `full`, machine ALDER (board `B760 Pro RS/D4`), 2026-12-12, baseline `a6053c69e25fc021004246e98533aa6ea62dbe94`. Code commit `f876645c`. `master` had not moved (`git merge master`: Already up to date), so the gate ran on the branch as it is.

**Map: pozycja osk → `run`** (rule `$own`; 38 rows, 3 calls, each used; the map edit was a text edit of the 38 `"run"` lines, CRLF and ASCII kept, `git diff --numstat a6053c69... -- tools/coverage-map.json` = `38 38`):

| Count | `run` | Steps |
|---|---|---|
| 17 | `tools/check-osk-netflix.ps1 -Target web` | setup, 1, 1b, 2, 3, 4, 4b, 4c, 5, 5b, 6, 6b, 6c, 6d, 7, cleanup, end |
| 10 | `tools/check-osk-netflix.ps1 -Target foreground` | F-setup, F1, F2, F3, F3v, F3p, F4, F5, F6, F-end |
| 11 | `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` | M-setup, M1, M2a, M2, M3, M4, M5, M6, M7, M-cleanup, M-end |

No item has a list `run`: no step belongs to more than one scenario (`$own` splits by `^F`, `^M`, other).

**Test of the map** (`tools/test-coverage-map.ps1`): the table of the three calls and `Get-OskScenarioCall` are at the top of the script (after the patterns); the rule is after the rule of the prefix, for a text and for each element of a list; `$Matches` is read before the next `-cmatch`. 9 new cases `osk-run-*` (the I/O Matrix), each negative case has `Has = @('MAPTEST FAIL: 1 problems')`. The help and the `run` row of `tools/coverage-map.schema.md` have one sentence (rule and line texts). `schemaVersion` is unchanged. `CoverageMapTestScriptTests.MinimumCases` (142) is not changed (see the triage log, deferred low row).

**Mutation (verify (2))**: in a working copy of `tools/test-coverage-map.ps1` the text rule was switched off (`elseif ($false -and ...)`); `pwsh ... -SelfTest` gave `SELFTEST FAIL: 5 of 164 cases` with `FAIL osk-run-web-on-foreground-step`, `osk-run-without-target`, `osk-run-foreground-on-moonlight-step`, `osk-run-moonlight-on-web-frame-step` and `osk-run-extra-parameter` red; the file was restored from a copy (same hash) and the self-test is `PASS` again.

**Stan `check-audio-tiles` i `check-home-s10` w mapie (HEAD `f876645c`, `master` = baza)**: `check-audio-tiles` has two `run` values: `tools/check-audio-tiles.ps1` (install, start, home, moonlight, web, end, isolation: 7) and `tools/check-audio-tiles.ps1 -CrashRecovery` (K, D, T: 3). The ticket says "trzy"; it names two and the map has two (no list, no third mode). `check-home-s10` has three: `tools/check-home-s10.ps1` (s10-edge, s10-moonlight, s10-desktop, each `needsPerson: true`: 3), `tools/check-home-s10.ps1 -InjectHome` (s10-shell-hung, s10-shell-top: 2) and `tools/check-home-s10.ps1 -Restore` (restore-edge, restore-chrome, restore-moonlight, restore-desktop: 4). No scenario rule was added for them (entry 6).

**Readers of `run`**: `git grep -nE '\.run\b' -- tools tests web/page web/shell web/contracts` on `f876645c` finds the field only in `tools/test-coverage-map.ps1` (`Get-ItemProblems` and the rule of the prefix and of the scenario). The other hits are `$case.run` of self-test tables (`check-netflix-pause`, `check-netflix-screens`, `check-shell-long-title`), the CI `defaults.run.shell` and `osk-overlay-probe` `errors.run`: not the map.

## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 16 findings (14 rows: row 1 holds three findings; the intent-alignment lens reported descriptively, its five divergences are rows 10-14) — high 0, medium 0, low 9, false 7, maybe-false 0; patches 0, deferred 1 (low, no DW entry)
- findings:
  - `[low]` `[reject]` Blind 1 / Edge 1 / Verification-gap other: the scenario table copies `$own` of `Get-OskStepResults` and nothing ties them — real, but the plan accepted it (Design Notes: "Reguła w teście mapy"); the comment names the source; a fix (parse `$own` with the AST) adds a new reader and a new failure mode to a gate step; not met in everyday use.
  - `[false]` `[reject]` Blind 2: the new `run` strings may not be valid calls, or a consumer may group by `run` — `check-osk-netflix.ps1:229-251` takes `-Target web|foreground` and `-ForegroundApp moonlight` with `-Target foreground`; grep of the readers of `run` (tools, tests, web) finds only `tools/test-coverage-map.ps1`, so no consumer groups by it.
  - `[low]` `[reject]` Blind 3: a list `run` on an osk item can hold one element only — by design: the scenarios are disjoint (17/10/11), so no item needs a list; the schema row says each element must equal the call.
  - `[low]` `[reject]` Blind 4: the `^F` / `^M` rule has edge cases with no case (`F-setup`, `f1`, `Mixed`) — the positive case `repo-copy` runs the rule on all 38 real items, which include `F-setup`, `M-setup`, `M-cleanup`, `cleanup` and `end`; a step that starts with F or M is foreground or moonlight by the rule of the check itself (`$own`, case-sensitive).
  - `[low]` `[reject]` Blind 5: more error-path cases (element 1 wrong, a non-string between valid elements, a non-osk check) — the rule is one expression in one place for the text and one for the list; the 9 cases cover each of its branches and the two lines of the prefix rule; more cases would repeat them.
  - `[low]` `[reject]` Blind 6: the schema cell is long and names `$own`; "the table at the top of the script" is at line 105 — cosmetic; the cell follows the form of the earlier rows and the schema names its sources.
  - `[low]` `[reject]` Edge 2: a list of the same wrong call twice gives the duplicate line and two scenario lines — two different causes (a duplicate and a wrong call each), each with its own line; improbable input; a fix adds a branch.
  - `[false]` `[reject]` Edge 3: an item `desktop:check-osk-netflix#<case>` gets no scenario rule — `check-osk-netflix.ps1` assigns no `$desktopCases`, so no such item can exist (the bijection of the desktop cases fails it); the ticket limits the rule to `check-osk-netflix#<step>`.
  - `[low]` `[defer]` Verification-gap 1: `MinimumCases = 142` in `CoverageMapTestScriptTests.cs` is below the 164 cases (it was below the 155 of the base) — pre-existing (the floor was not raised by 6.4 either) and the plan says "Bez zmian" for that file; harm: a drop of up to 22 cases passes the xUnit guard. Not a DW entry (low); named under `Open` in the handoff.
  - `[false]` `[reject]` Intent-alignment 1: the exact-equality rule is stricter than "the call of its scenario" — Design Notes decision "Wywołanie równe, nie prefiks parametrów": simple and unambiguous; the ticket text gives the three calls as the whole set.
  - `[false]` `[reject]` Intent-alignment 2: no list value for a step common to several scenarios — the ticket says "pozycja kroku wspólnego dostaje listę"; the base has no such step (scenarios disjoint, 17/10/11 by `$own`); recorded in Implementation Notes.
  - `[false]` `[reject]` Intent-alignment 3: the audit of `check-audio-tiles` and `check-home-s10` is not in the diff — it belongs to the plan (Implementation Notes), not to a file under `tools/`.
  - `[false]` `[reject]` Intent-alignment 4: the negative case is a static rule in the map test, not a live evaluation of false lines — the ticket's verify (2) names the map test as the first choice; the live evaluation is entry 6.
  - `[false]` `[reject]` Intent-alignment 5: the schema file is not named in the ticket's "Pliki" — the schema row is the place of the line texts ("Pomoc skryptu mówi, że teksty linii są w schemacie"), the plan's tasks name it.

## Design Notes

**Reguła w teście mapy, nie tylko w żywym biegu (2026-12-12 (auto), plan 6.5).** Ticket pozwala na dwa miejsca przypadku ujemnego (verify (2)): test mapy albo test wpisu 6 na fałszywych liniach. Wybór: test mapy. Powód: zła wartość `run` jest wtedy czerwona w bramce każdego ticketu, a nie dopiero w pierwszym żywym biegu epiki (AD-22 nazywa ją wtedy błędem mapy i ticketem naprawczym). Reguła jest w istniejącym kroku `coverage-map`, więc bramka nie dostaje nowego kroku. Koszt: tabela scenariuszy powtarza regułę `$own` z `Get-OskStepResults`. Gdy check zmieni podział kroków, mapa i tabela zmieniają się razem; komentarz tabeli nazywa źródło. Reguła sprawdza tylko `check-osk-netflix`; `check-audio-tiles` i `check-home-s10` ocenia wpis 6.

**Wywołanie równe, nie prefiks parametrów (2026-12-12 (auto), plan 6.5).** Reguła wymaga wywołania równego wywołaniu scenariusza. To proste i jednoznaczne; parametr dodatkowy (np. `-StrictKnownRed`) w `run` pozycji osk wymaga zmiany tabeli w tym samym commicie.

**`-Target web` jawnie (2026-12-12 (auto), plan 6.5).** `web` to wartość domyślna `-Target`, ale `run` każdej pozycji osk nazywa swój scenariusz (AD-22: `run` ma wybierać scenariusz kroku), a trzy wartości w mapie są wtedy trzema nazwanymi scenariuszami z ticketu. `-ForegroundApp notepad` nie jest dopisany: ticket i pomoc checku nazywają scenariusz `-Target foreground`.

Przykład pozycji po zmianie:

```json
      "id": "check-osk-netflix#F1",
      "status": "live-only",
      "reason": "OK on the native tile starts the real Notepad ...",
      "run": "tools/check-osk-netflix.ps1 -Target foreground"
```

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: `PASS` każdego przypadku, `SELFTEST PASS: <n> cases`, kod 0 (Windows PowerShell 5.1).
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` -- expected: to samo w PowerShell 7.
- W narzędziu PowerShell: `$m = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $m.items | Where-Object { $_.id -like 'check-osk-netflix#*' } | Group-Object run | ForEach-Object { '{0} {1}' -f $_.Count, $_.Name }` -- expected: trzy wiersze: `17 tools/check-osk-netflix.ps1 -Target web`, `10 tools/check-osk-netflix.ps1 -Target foreground`, `11 tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight`.
- W narzędziu PowerShell: `foreach ($f in 'tools/coverage-map.json','tools/coverage-map.schema.md','tools/test-coverage-map.ps1') { $b = [IO.File]::ReadAllBytes((Resolve-Path $f)); "$f bom=$($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF) nonascii=$(@($b | Where-Object { $_ -gt 0x7F }).Count)" }` -- expected: każdy plik `bom=False nonascii=0`.
- `git diff --numstat a6053c69e25fc021004246e98533aa6ea62dbe94 -- tools/coverage-map.json` (przed scaleniem `master`) -- expected: `38 38`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: zielone, w tym `CoverageMapTestScriptTests`; cały wynik w `%TEMP%\mediastation-briefs\6.5-dev-test-<k>.log`, ścieżka i nazwy czerwonych testów w `## Implementation Notes`.
- `tools/run-gates.ps1` (w tle, limit co najmniej 45 min; ok. 1200 s na ALDER plus czekanie na mutex bramki; po scaleniu `master`) -- expected: ostatnia linia `GATE PASS`, linia `MAP covered=33 live-only=252 gap=0`.

**Record (dev, ALDER, 2026-12-12; code commit `f876645c`, tools unchanged after it):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` (5.1) -- exit 0, `SELFTEST PASS: 164 cases`, commit `f876645c`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` (7) -- exit 0, `SELFTEST PASS: 164 cases`, commit `f876645c`.
- `Group-Object run` of the 38 osk items -- three rows, `17 ... -Target web`, `10 ... -Target foreground`, `11 ... -Target foreground -ForegroundApp moonlight`, commit `f876645c`.
- BOM and bytes above 0x7F of the three files -- `bom=False nonascii=0` for each (also CRLF only: map 1809, schema 147, script 1604 lines), commit `f876645c`.
- `git diff --numstat a6053c69e25fc021004246e98533aa6ea62dbe94 -- tools/coverage-map.json` (before the merge of `master`, which was a no-op) -- `38 38`.
- Mutation of the text rule (see Implementation Notes) -- `pwsh ... -SelfTest` exit 1, `SELFTEST FAIL: 5 of 164 cases`, the working copy restored (same hash).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1` (with `__COMPAT_LAYER` removed; background, limit 90 min; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` is its step 1, once) -- exit 0, last line `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6417 failed=0 skipped=0 desktopExcluded=110`, 1223 s, commit `f876645c` (HEAD `b6c5674a`, plan only). Full output: `%TEMP%\mediastation-briefs\6.5-dev-test-1.log`. Red tests: none. No DW entry.
- Matrix Test Audit: the 9 rows of the I/O Matrix have the 9 cases `osk-run-*` (names as in the matrix), and the row "mapa repo" has the gate step `coverage-map` (`MAP ...`, no `FAIL` line) and the case `repo-copy`; all ran in the self-test (5.1 and 7) and in the gate (`CoverageMapTestScriptTests` ran in step 1).

**Live (not-applicable: live checks off):**
- Żywy bieg trzech wywołań `check-osk-netflix` (`-Target web`, `-Target foreground`, `-Target foreground -ForegroundApp moonlight`) i sprawdzenie, że żadna pozycja osk nie dostaje linii `not-selected` z wywołania swojego `run`: `not-applicable`, powód `live checks off`. Ten bieg należy do skryptu biegu (wpis 6) i do żywego biegu epiki.

## Auto Run Result

Etap dev (bmad-build-auto, route `full`, pinned), maszyna ALDER (2026-12-12), baza `a6053c69e25fc021004246e98533aa6ea62dbe94`, commit kodu `f876645c`. Wynik: `built`.

- Zmiana: `run` każdej z 38 pozycji `check-osk-netflix#*` w `tools/coverage-map.json` to wywołanie scenariusza jej kroku (17 `-Target web`, 10 `-Target foreground`, 11 `-Target foreground -ForegroundApp moonlight`); test mapy ma regułę zgodności `run` ze scenariuszem kroku (tekst i element listy, wywołanie równe, jedna linia na przyczynę) i 9 nowych przypadków `osk-run-*`; schemat opisuje regułę i teksty linii.
- Pliki: `tools/coverage-map.json` (38 linii `run`, `38 38`), `tools/test-coverage-map.ps1` (tabela, `Get-OskScenarioCall`, reguła, pomoc, 9 przypadków), `tools/coverage-map.schema.md` (wiersz `run`); plan.
- Przegląd (thorough, 4 soczewki): 16 ustaleń, 0 `patch`, 1 `defer` (low, bez wpisu DW: `MinimumCases = 142` poniżej 164 przypadków, istniejące od bazy), reszta odrzucona z powodem w `## Review Triage Log`.
- Weryfikacja: self-test 5.1 i 7 `SELFTEST PASS: 164 cases`; mutacja reguły: 5 z 164 przypadków czerwonych; bramka `GATE PASS` (exit 0, 1223 s), `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6417 failed=0 skipped=0`; log `%TEMP%\mediastation-briefs\6.5-dev-test-1.log`. Pozycja żywa (bieg trzech wywołań): `not-applicable`, powód `live checks off`.
- Follow-up review: `false` (0 poprawek).
- Ryzyka resztkowe: tabela scenariuszy w teście mapy powtarza regułę `$own` z `check-osk-netflix.ps1` (jedno miejsce, komentarz nazywa źródło; zmiana podziału kroków wymaga zmiany mapy i tabeli w jednym commicie); żywy bieg (wpis 6) nie był uruchamiany.
- Rozbieżność ticketu: `check-audio-tiles` ma w mapie dwie wartości `run`, nie trzy (ticket wymienia dwie); `check-home-s10` trzy.
- Brak wpisów DW.
