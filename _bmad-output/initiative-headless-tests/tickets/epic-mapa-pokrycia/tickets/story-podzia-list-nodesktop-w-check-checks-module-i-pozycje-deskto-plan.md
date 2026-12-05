---
title: 'Podział list -NoDesktop w check-checks-module i pozycje desktop: przypadków (DW-419)'
type: feature
ticket: 21
created: '2026-12-05'
status: built
baseline_revision: '3f4a9c496554443c8ade87eb0e6f1d4a82add098'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md', '{project-root}/tools/adr-gate-nodesktop-skips-headless-edge-cases.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `tools/check-checks-module.ps1` ma jedną listę 15 nazw (`$desktopCases`): 8 przypadków pulpitu i 7 przypadków Edge headless, choć AD-18, AD-20 i ADR `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` każą je rozdzielić. Przypadek `nodesktop-cases-named` sprawdza tylko, że nazwa ma wywołanie `Report -Name`, a nie, że wywołanie leży w gałęzi, którą `-NoDesktop` omija (DW-419). Mapa nie ma pozycji `desktop:check-checks-module#<przypadek>`, a test mapy ich nie ocenia (AD-22).

**Approach:** Check dostaje dwie listy (`$desktopCases`: 8, `$deferredEdgeCases`: 7), dwie linie końcowe (`NODESKTOP excluded=8`, `DEFERRED excluded=7`) i strażnika AST gałęzi dla obu list. Bramka daje FAIL kroku bez linii `DEFERRED` i drukuje `deferred=<n>` w linii `CHECKS`. Test mapy czyta `$desktopCases` z AST i robi bijekcję z pozycjami `desktop:<check>#<przypadek>`; mapa dostaje 8 pozycji `live-only`. Test tekstu bramki dostaje potykacz: krok L3 w tabeli i niepusta lista odroczona dają czerwień.

## Boundaries & Constraints

**Always:**
- Kod, komentarze, wyjście skryptów i teksty mapy po angielsku, ASD-STE100, tylko ASCII. `.ps1`, `.cs`, mapa, schemat `.md`: bez BOM, CRLF. `deferred-work.md` i ADR: UTF-8 bez BOM, LF, po polsku. Skrypty działają w Windows PowerShell 5.1 i w pwsh 7.
- **`tools/check-checks-module.ps1`:**
  - Dwa literały najwyższego poziomu w miejscu dzisiejszej listy (155–160), każdy w formie `$<nazwa> = @(` … `)` w osobnych liniach: `$desktopCases` = `save-evidence-record`, `save-evidence-passthru`, `save-evidence-physical-pixels`, `save-evidence-on-problem`, `save-evidence-window`, `window-class-own-window`, `window-class-zero`, `save-evidence-window-gone` (8, ta kolejność); `$deferredEdgeCases` = 7 nazw `fetch-interceptor-*` z dzisiejszej listy (ta sama kolejność). Komentarz nad nimi: ADR, DW-409, „empty when the step npm-test-edge is in the table of the gate”.
  - Pod `-NoDesktop` (linia 175): najpierw `Write-CaseResult -Result SKIP -Reason '-NoDesktop'` dla każdej nazwy `$desktopCases`, potem `-Reason 'deferred DW-409'` dla każdej nazwy `$deferredEdgeCases`, oba z `-Ledger $caseLedger`. Na końcu (1779): `NODESKTOP excluded=<liczba $desktopCases>`, zaraz potem `DEFERRED excluded=<liczba $deferredEdgeCases>`, obie tylko z `-NoDesktop`, przed linią werdyktu.
  - Gałęzie bez Edge (1465, 1466): filtr `$desktopCases | Where-Object { $_ -clike 'fetch-interceptor-*' }` zamienić na `$deferredEdgeCases`. Powody `msedge.exe not found` i `port 9228 is busy` bez zmian.
  - Przypadek `nodesktop-cases-named` (177–180) znika. W jego miejscu dwa przypadki, oba biegną zawsze:
    - `nodesktop-cases-in-branch`: reguła (funkcja skryptu, np. `Get-NoDesktopBranchProblems -Ast <ScriptBlockAst>`) na AST własnego pliku (`$PSCommandPath`).
    - `nodesktop-branch-rule`: ta sama reguła na źródłach z I/O Matrix (tekst w pamięci, `[Parser]::ParseInput`); przypadek przechodzi, gdy każde źródło daje oczekiwaną liczbę problemów (0 albo ≥1), a detail FAIL nazywa źródło i jego problemy.
  - Reguła (zwraca listę tekstów problemów; pusta = dobrze): oba literały są przypisaniem najwyższego poziomu, raz, w formie `@(...)` stałych łańcuchów (bez zmiennej i wyrażenia; brak listy = problem); `$desktopCases` nie jest pusta; żadna nazwa nie jest dwa razy w jednej liście ani w obu; każda nazwa obu list ma co najmniej jedno wywołanie `Report -Name '<nazwa>'` (stały łańcuch, porównanie ordinalne); każde takie wywołanie leży w gałęzi, którą `-NoDesktop` omija. Gałąź omijana: (a) ciało klauzuli `if`/`elseif`, której warunek to `-not $NoDesktop` albo `!$NoDesktop`; (b) ciało klauzuli `elseif` o indeksie ≥1 albo `else` instrukcji `if`, której pierwsza klauzula ma warunek `$NoDesktop`. Wystarczy jeden taki przodek wywołania. Nazwa zmiennej bez wielkości liter, jak w PowerShell.
  - Nagłówek: akapit `fetch-interceptor-live-*` (82–84), akapit `nodesktop-cases-named` (115–116) i akapit `-NoDesktop` z `.PARAMETER NoDesktop` (120–129) opisują dwie listy, dwa powody, dwie linie i dwa nowe przypadki; liczba „15” znika z tekstu.
  - Bez `$Steps`, bez linii `STEP` (AD-22: „`check-checks-module.ps1` nie deklaruje `$Steps`”).
- **`tools/run-gates.ps1`:**
  - W `Invoke-GateStep` dla `$noDesktopCheck` (866–873): także `$deferred = Get-CountLine -Text <log> -Name 'DEFERRED'`; `$null` to FAIL kroku z powodem `no line "DEFERRED excluded=<n>" in the log` (dopisany do powodu jak `NODESKTOP`). `$deferred = $null` na starcie funkcji (obok 779). Obiekty wyniku (767, 901) dostają pole `Deferred`.
  - Porównanie DW-428 (885–892): linie `deferred DW-409` porównuje się z `$deferred` tylko, gdy nie jest `$null` (jak `-NoDesktop`); tekst różnicy `'{0}: {1} lines "CASE SKIP <case>: deferred DW-409" but the line "DEFERRED excluded={2}"'`; zwrot „no line means 0” znika z kodu, komentarzy i nagłówka.
  - Linia raportu (1305): `'CHECKS runs={0} failed={1} desktopExcluded={2} deferred={3}'`; `deferred` = suma `Deferred` obu biegów `$noDesktopCheck` albo `n/a`, gdy któremuś brak liczby (reguła jak `desktopExcluded`). `deferred` > 0 nie jest FAIL (to dopiero epic-kontrakt-strony-headless).
  - Zaślepka czystego checku (645–654): `check-checks-module` drukuje 8 linii `CASE SKIP stub-skipped-case-<k>: -NoDesktop` (7 w `[7]` przypadku `nodesktop-count-mismatch`) i 7 linii `CASE SKIP stub-deferred-case-<k>: deferred DW-409` (6 w `[7]` przypadku `deferred-count-mismatch`), potem `NODESKTOP excluded=8` (bez niej w `[5.1]` przypadku `no-nodesktop-line`) i `DEFERRED excluded=7` (bez niej w `[5.1]` przypadku `no-deferred-line`). Przypadek `deferred-skip` znika.
  - Przypadki self-testu: zmiany i nowe z I/O Matrix (tabela „bramka”). Razem 43 − 1 + 2 = 44.
  - Nagłówek (49–51, 78–80, 88–90) i komentarze 170–172, 190: dwie linie, brak linii `DEFERRED` = FAIL, pole `deferred=`, „15 cases” → 8 i 7.
- **`tools/test-coverage-map.ps1`:**
  - Plik checku parsuje się raz na bieg mapy (jeden `ParseFile` na plik; ten sam AST dla `$Steps` i `$desktopCases`). Logikę literału wspólną dla `$Steps` i `$desktopCases` wolno wydzielić; teksty FAIL `$Steps` zostają bajt w bajt.
  - Deklaracja `$desktopCases` w pliku `check-*.ps1` (AST, tylko najwyższy poziom, prefiks zakresu dozwolony, nazwa bez wielkości liter): reguły jak `$Steps`, teksty: `FAIL <check>: the file assigns $desktopCases <n> times at the top level; it must do it once`, `FAIL <check>: $desktopCases must be a literal @(...) of strings (an array of constant strings, no variable and no expression)`, `FAIL <check>: the case "<x>" is not an id of the form [0-9A-Za-z][0-9A-Za-z-]*`, `FAIL <check>: the case "<x>" is in $desktopCases twice`. Pusta lista jest dozwolona. Check z błędem składni albo złą deklaracją `$desktopCases` nie ma bijekcji przypadków (jak `$skipped` kroków); zła deklaracja `$desktopCases` nie zmienia bijekcji kroków tego checku, a zła deklaracja `$Steps` nie zmienia bijekcji przypadków.
  - Bijekcja (tylko gdy `$itemsOk`, po bijekcji klas): każdy przypadek `<c>` z `$desktopCases` checku `<check>` ma pozycję `desktop:<check>#<c>`, inaczej `FAIL desktop:<check>#<c>: the case is in $desktopCases of <check> but has no item in the map`; każda pozycja o id `^desktop:(check-[a-z0-9-]+)#(.+)\z` ma przypadek w deklaracji tego checku, inaczej `FAIL <id>: the item has no case in a $desktopCases declaration`. Porównania ordinalne. Kolejność linii: przypadki checków w kolejności nazw checków i listy, potem pozycje.
  - Taka pozycja z niepustym `run` (string) ma `run` równy `tools/<check>.ps1` albo zaczynający się od `tools/<check>.ps1 `, inaczej `FAIL <id>: run must start with tools/<check>.ps1` (ten sam tekst co dla `<check>#<step>`).
  - Bijekcja klas `Desktop` dalej pomija id z `$desktopCaseIdPattern`. Nagłówek: „Not checked yet” mówi tylko o 3.22; nowy akapit „Desktop cases of a check (ticket 3.21)” z regułami i trzema nowymi tekstami FAIL; zdanie „The ids `desktop:check-<check>#<case>` are not judged here (ticket 3.21)” (38) i komentarze 90, 778 aktualne.
  - Self-test: przypadek `desktop-case-item-not-judged` (996) znika; przypadki z tabeli „mapa” I/O Matrix dochodzą. Razem 105 − 1 + 14 = 118.
- **`tools/coverage-map.json`:** 8 pozycji z Design Notes na końcu `items`, w tej kolejności, formatowanie jak inne pozycje: `status` `live-only`, `reason` z tabeli, `run` = `tools/check-checks-module.ps1`.
- **`tools/coverage-map.schema.md`:** wiersz `id` (24): bijekcję `desktop:check-<check>#<case>` sprawdza test mapy (ticket 3.21), bez „not checked yet” dla niej. Nowa sekcja „Desktop cases of a check” po „Desktop classes”: źródło (`$desktopCases`, AST), przypadki Edge headless bez pozycji (`$deferredEdgeCases`, ADR), trzy teksty FAIL bijekcji i `run`, `run` = `tools/check-checks-module.ps1` (L5; seed `-DesktopOnly` z AD-22 to praca epic-zywy-bieg-raz-na-epike). Akapit „Skips” (61): brak linii `DEFERRED` to FAIL kroku, nie 0.
- **`tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`:** literał w teście 201 → `'CHECKS runs={0} failed={1} desktopExcluded={2} deferred={3}'`. Nowa czysta metoda statyczna (np. `DeferredListProblem(string[] stepLines, string checkText)`): bez literału `$deferredEdgeCases = @(` … `)` w tekście checku (regex `(?ms)^\$deferredEdgeCases = @\((.*?)^\)`) = problem „the list $deferredEdgeCases is not in tools/check-checks-module.ps1”; krok `Name = 'npm-test-edge'` w liniach kroków i co najmniej jedna nazwa `'...'` w literale = problem z liczbą nazw i powodem (ADR, „AD-19: each SKIP of an Edge case is a FAIL”); inaczej `null`. Nowy `[Fact]` na prawdziwych plikach (`StepLines()`, tekst `tools/check-checks-module.ps1`) wymaga `null`; nowy `[Theory]` z 4 wierszami z I/O Matrix (tabela „potykacz”).
- **`tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`:** `MinimumCases` 43 → 44, komentarz „ticket 3.21: one new case (no-deferred-line); deferred-skip became deferred-count-mismatch”.
- **`tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`:** `MinimumCases` 105 → 118, komentarz „ticket 3.21: 14 for the desktop cases of a check, one of them in place of a case of 3.20”.
- **`_bmad-output/initiative-mediastation-mvp/deferred-work.md`:** pod DW-419 linia `Update 2026-12-05 (auto), Dev 3.21, ran on <maszyna>:` co zrobiono (dwie listy, linie, `deferred=`, strażnik AST obu list, bijekcja mapy), commit kodu; `status: done`. Plik kończy się `\n`.
- **`tools/adr-gate-nodesktop-skips-headless-edge-cases.md`:** na końcu jedna linia `Wykonanie: ticket 3.21 (2026-12-05, epic-mapa-pokrycia): …` (listy, linie, pole `deferred=`, test mapy, potykacz w `RunGatesScriptTests`). Status i decyzja bez zmian.

**Never:**
- Bez zmiany tego, co przypadki sprawdzają (ciała `Report`, `Save-Evidence`, Edge), bez przywrócenia przypadków Edge do bramki, bez poprawki DW-409, bez FAIL dla `deferred` > 0.
- Bez `$Steps`, linii `STEP` i `$ExcludedSteps` w `check-checks-module.ps1`; bez nowego kroku bramki i nowego pliku w `tools/`; bez zmiany `tools/MediaStation.Checks.psm1`, innych checków, `src/`, `web/`, `AGENTS.md`, architektury, `.github/`.
- Bez pozycji `desktop:` dla przypadków Edge headless; bez zmiany id, `status`, `reason`, `run` dzisiejszych pozycji mapy.
- Bez naprawy DW-429, DW-430, DW-431, DW-432, DW-433 (ten ostatni idzie do 3.22) i bez lintu zagnieżdżonych `$steps` (3.22). Bez pól `tracker_id`/`remote` i narzędzi trackera.
- Bez biegu `check-checks-module.ps1` bez `-NoDesktop`, bez testów `Desktop` (tylko `--filter "Category!=Desktop"`), aplikacji, Edge z oknem, żywego checku i konta: live checks off.

## I/O & Edge-Case Matrix

**Check** (`check-checks-module.ps1`; przypadek `nodesktop-branch-rule` na źródłach w pamięci; `L` = `$desktopCases = @('a')` i `$deferredEdgeCases = @('b')` w osobnych liniach; „wywołanie” = `Report -Name '<x>' -Ok $true`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `-NoDesktop` 5.1 i 7 | prawdziwy plik | 8 × `CASE SKIP <c>: -NoDesktop`, 7 × `CASE SKIP <c>: deferred DW-409`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`, `CASE PASS nodesktop-cases-in-branch`, `CASE PASS nodesktop-branch-rule`, exit 0 | brak linii: FAIL kroku w bramce |
| `nodesktop-cases-in-branch` | AST własnego pliku | 0 problemów | problem: `CASE FAIL` z listą |
| rule `not-branch` | `L`; `if (-not $NoDesktop) {` wywołanie `a` `}`; `if ($NoDesktop) { } else {` wywołanie `b` `}` | 0 | inna liczba: FAIL przypadku |
| rule `bang-and-elseif` | `L`; `if (!$NoDesktop) {` `a` `}`; `if ($NoDesktop) { } elseif ($x) {` `b` `}` | 0 | jw. |
| rule `top-level-call` | `L`; `a` i `b` w gałęziach, plus wywołanie `a` na najwyższym poziomie | ≥1 (nazwa `a`) | jw. |
| rule `call-in-nodesktop-body` | `L`; `if ($NoDesktop) {` `a` `}`; `b` w gałęzi | ≥1 | jw. |
| rule `else-of-not` | `L`; `if (-not $NoDesktop) { } else {` `a` `}`; `b` w gałęzi | ≥1 | jw. |
| rule `deferred-outside` | `L`; `a` w gałęzi, `b` na najwyższym poziomie | ≥1 (nazwa `b`) | jw. |
| rule `no-call` | `L`; tylko `a` w gałęzi | ≥1 (`b` bez wywołania) | jw. |
| rule `name-in-both-lists` | `$desktopCases = @('a')`, `$deferredEdgeCases = @('a')`, `a` w gałęzi | ≥1 | jw. |
| rule `double-in-list` | `$desktopCases = @('a', 'a')`, `$deferredEdgeCases = @('b')`, oba w gałęziach | ≥1 | jw. |
| rule `not-literal` | `$desktopCases = @('a', $x)`, `$deferredEdgeCases = @('b')`, oba w gałęziach | ≥1 | jw. |
| rule `missing-list` | tylko `$desktopCases = @('a')`, `a` w gałęzi | ≥1 | jw. |

**Bramka** (`run-gates.ps1 -SelfTest`; `[5.1]`/`[7]` = kroki `check-checks-module`):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `all-pass` | zaślepki z liczbami 8 i 7 | `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=14 failed=0 skipped=30`, `cases.jsonl` ma rekord `"case":"stub-deferred-case-1","result":"SKIP","reason":"deferred DW-409"`, `GATE PASS` | FAIL przypadku |
| `pure-fail` | jak dziś | `CHECKS runs=14 failed=1 desktopExcluded=16 deferred=14` | jw. |
| `no-nodesktop-line` | jak dziś | `CHECKS runs=14 failed=1 desktopExcluded=n/a deferred=14` | jw. |
| `no-host` | jak dziś | `CHECKS runs=14 failed=7 desktopExcluded=n/a deferred=n/a` | jw. |
| `nodesktop-count-mismatch` | 7 linii `-NoDesktop` w `[7]` | `FAIL check-checks-module [7]`, `7 lines "CASE SKIP <case>: -NoDesktop" but the line "NODESKTOP excluded=8"`, `PASS ... [5.1]` | jw. |
| `deferred-count-mismatch` (zamiast `deferred-skip`) | 6 linii `deferred DW-409` w `[7]` | `FAIL check-checks-module [7]`, `6 lines "CASE SKIP <case>: deferred DW-409" but the line "DEFERRED excluded=7"`, `PASS ... [5.1]`, `GATE FAIL` | jw. |
| `no-deferred-line` (nowy) | bez `DEFERRED` w `[5.1]` | `FAIL check-checks-module [5.1]`, `no line "DEFERRED excluded=<n>" in the log`, `CHECKS runs=14 failed=1 desktopExcluded=16 deferred=n/a`, `PASS ... [7]`, `GATE FAIL` | jw. |

**Mapa** (`test-coverage-map.ps1 -SelfTest`; `copy` = mapa repo i `tools\` repo; `fixture` = `check-fake.ps1` = `$fake` plus podane linie, mapa `$fixtureItems` plus podane pozycje `desktop:check-fake#<c>` `live-only` z `run` `tools/check-fake.ps1`; `Fail` = jedyne miejsca linii FAIL):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `desktop-case-without-item` | `copy`, bez `desktop:check-checks-module#save-evidence-record` | kod 1, `Fail` = ten id, `the case is in $desktopCases of check-checks-module but has no item in the map` | FAIL przypadku |
| `desktop-case-item-without-case` | `copy`, plus `desktop:check-checks-module#window-case` | kod 1, `Fail` = ten id, `the item has no case in a $desktopCases declaration` | jw. |
| `desktop-case-item-of-deferred-case` | `copy`, plus `desktop:check-checks-module#fetch-interceptor-live-cleanup` | kod 1, `Fail` = ten id, jw. | jw. |
| `desktop-case-item-case-differs` | `copy`, `...#save-evidence-record` → `...#Save-evidence-record` | kod 1, `Fail` = oba id | jw. |
| `desktop-case-item-bad-run` | `copy`, `run` pozycji `...#save-evidence-record` = `tools/check-other.ps1` | kod 1, `Fail` = ten id, `run must start with tools/check-checks-module.ps1` | jw. |
| `desktop-cases-fixture-pass` | `$desktopCases = @('a', 'b')`, `$deferredEdgeCases = @('c')`; pozycje `a`, `b` | kod 0, `MAP covered=1 live-only=4 gap=3`, `MAPTEST PASS` | jw. |
| `desktop-case-moved-to-deferred` | `$desktopCases = @('a')`, `$deferredEdgeCases = @('b')`; pozycje `a`, `b` | kod 1, `Fail` = `desktop:check-fake#b`, `has no case` | jw. |
| `desktop-case-moved-to-desktop` | `$desktopCases = @('a', 'b')`, `$deferredEdgeCases = @()`; pozycja `a` | kod 1, `Fail` = `desktop:check-fake#b`, `has no item` | jw. |
| `desktop-cases-empty` | `$desktopCases = @()`; bez pozycji | kod 0, bez FAIL | jw. |
| `desktop-cases-not-literal` | `$x = 'b'`, `$desktopCases = @('a', $x)`; pozycja `a` | kod 1, `Fail` = `check-fake`, `$desktopCases must be a literal` | jw. |
| `desktop-cases-twice` | `$desktopCases = @('a')` dwa razy; pozycja `a` | kod 1, `Fail` = `check-fake`, `times at the top level` | jw. |
| `desktop-cases-duplicate` | `$desktopCases = @('a', 'a')`; pozycja `a` | kod 1, `Fail` = `check-fake`, `is in $desktopCases twice` | jw. |
| `desktop-cases-only-in-function` | `function Get-X { $desktopCases = @('a') }`; pozycja `a` | kod 1, `Fail` = `desktop:check-fake#a`, `has no case` | jw. |
| `desktop-case-item-of-missing-check` | pozycja `desktop:check-nosuch#a` (`run` `tools/check-nosuch.ps1`) | kod 1, `Fail` = ten id, `has no case` | jw. |

**Potykacz** (`[Theory]` w `RunGatesScriptTests`, metoda czysta):

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `l3-and-names` | linia kroku `Name = 'npm-test-edge'`; literał z `'fetch-interceptor-live-cleanup'` | problem (nie `null`) | asercja |
| `l3-and-empty-list` | ta sama linia kroku; literał `@(` + `)` | `null` | jw. |
| `no-l3-and-names` | kroki bez `npm-test-edge`; literał z nazwą | `null` | jw. |
| `no-literal` | tekst checku bez `$deferredEdgeCases` | problem | jw. |

</intent-contract>

## Code Map

Numery linii na `3f4a9c4`. Maszyna planu: ALDER (B760 Pro RS/D4, Windows 11 Home).

- `tools/check-checks-module.ps1` (1782 linie, CRLF, ASCII): nagłówek 1–139 (akapit `fetch-interceptor-live-*` 76–84, `nodesktop-cases-named` 115–116, `-NoDesktop` 120–129), `param` 140, import `Write-CaseResult` i `$caseLedger` 151–152, lista 153–160, `Report` 162–166, `Get-HostText` 168–172, linie `SKIP` 175 (już przez `Write-CaseResult`, od 3.4), `nodesktop-cases-named` 177–180, parse i reguły AST innych przypadków od 182 (wzór reguł na krótkich źródłach), gałąź pulpitu `if (-not $NoDesktop)` 904–952 (8 wywołań przypadków pulpitu: 910, 911, 924, 930, 946, 948, 949, 951; `save-evidence-physical-pixels` tylko przy zrzucie i trybie z WMI), Edge 1456–1543 (`if ($NoDesktop) { } elseif … elseif … else {…}`; 7 wywołań przypadków Edge: 1513, 1517, 1520, 1523, 1530, 1532, 1542; filtr `fetch-interceptor-*` 1465–1466), `NODESKTOP` 1778–1779, werdykt 1780–1782. Bez `$Steps` i `$ExcludedSteps` (grep: 0).
- `tools/run-gates.ps1` (1321 linii): nagłówek 49–51, 78–80, 88–90; `$allowedSkipReasons` 170–172 (już ma `deferred DW-409`, 3.6); `$noDesktopCheck` 190–191; `Get-NoDesktopCount` 498–504; `Get-CountLine` 506–512 (już czyta `DEFERRED`); `Invoke-GateStep`: wynik bez biegu 767, `$excluded = $null` 779, `NODESKTOP` 866–873, liczenie `SKIP` i DW-428 874–896 (889: „no line means 0”), wynik 901; zaślepka czystego checku 637–657; `Invoke-SelfTest` przypadki 1064–1124 (`all-pass` 1065, `pure-fail` 1077, `no-nodesktop-line` 1078, `no-host` 1091, `nodesktop-count-mismatch` 1109, `deferred-skip` 1110), podsumowanie 1244; raport 1301–1305.
- `tools/test-coverage-map.ps1` (1120 linii): nagłówek 1–69 („Not checked yet” 31, zdanie 3.21 w 38), wzorce 83–104 (`$desktopCaseIdPattern` 91, `$stepIdPattern` 87), `Get-StepsDeclaration` 160–223 (wzór literału i reguł), `Get-CoverageMapReport` 669–800 (`run` checku 731–734, pętla plików 750–762 — tu jeden parse, bijekcja kroków 763–777, klas 778–794 — tu dochodzi bijekcja przypadków), `Invoke-SelfTest` 844–1117 (`$fake`, `$fixtureItems` 857–861, `$desktopItem` przy przypadkach 3.20, `desktop-case-item-not-judged` 996, pętla 1014–1111).
- `tools/coverage-map.json` (277 pozycji, `MAP covered=2 live-only=244 gap=31`): ostatnia pozycja `desktop:MediaStation.App.Tests.WindowManagerProbeHarnessTests`.
- `tools/coverage-map.schema.md` (99 linii, CRLF): wiersz `id` 24, „Skips” 61, „Desktop classes” 71–89.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` (288 linii): `StepLines()`, `ReadScript()`, literał `CHECKS` 201, test `npm-test-edge` 114–125 (wzór).
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs`: `MinimumCases` 16 (43).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`: `MinimumCases` 22 (105), komentarz 19–21.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF): `DW-419` (status open); ostatni wpis `DW-442`.
- `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` (16 linii, PL).

## Tasks & Acceptance

**Execution:**
- [x] `tools/check-checks-module.ps1` -- dwie listy, linie `SKIP` i końcowe, filtr Edge, reguła gałęzi i dwa przypadki w miejscu `nodesktop-cases-named`, nagłówek -- AD-20, ADR, DW-419; verify (1) i (3).
- [x] `tools/run-gates.ps1` -- FAIL bez `DEFERRED`, pole `Deferred`, `deferred=` w `CHECKS`, zaślepki 8/7, przypadki self-testu, nagłówek -- verify (2), (3), (4).
- [x] `tools/test-coverage-map.ps1` -- jeden parse na plik, deklaracja `$desktopCases`, bijekcja przypadków, reguła `run`, 14 przypadków self-testu, nagłówek -- AD-22, verify (3).
- [x] `tools/coverage-map.json` -- 8 pozycji z Design Notes -- AD-22 (pozycje `desktop:` przypadków pulpitu).
- [x] `tools/coverage-map.schema.md` -- wiersz `id`, sekcja „Desktop cases of a check”, „Skips” -- schemat mówi, co test sprawdza.
- [x] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- literał `CHECKS`, potykacz (`[Fact]` i `[Theory]` 4 wiersze) -- ADR „Potykacz”.
- [x] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases` 44 -- nikt nie usunie przypadku bez czerwieni.
- [x] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases` 118 -- jw.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-419 `done` z linią Update -- zamknięcie wpisu.
- [x] `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` -- linia „Wykonanie” -- zamknięcie ADR w części tej epiki.
- [x] Ten plan -- liczby „po”, zapis poleceń z kodem wyjścia i commitem, bramka -- dowód.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/check-checks-module.ps1 -NoDesktop` biegnie w 5.1 i w pwsh, then exit 0, `All module cases passed.`, dokładnie 8 linii `CASE SKIP <c>: -NoDesktop` z nazwami `$desktopCases` i 7 linii `CASE SKIP <c>: deferred DW-409` z nazwami `fetch-interceptor-*`, linie `NODESKTOP excluded=8` i `DEFERRED excluded=7` przed `All module cases passed.`, `CASE PASS nodesktop-cases-in-branch` i `CASE PASS nodesktop-branch-rule`, brak `nodesktop-cases-named`, 167 linii `CASE PASS` (166 przed).
- Given kopia `tools\` w folderze tymczasowym, when w kopii `check-checks-module.ps1` dostaje na najwyższym poziomie linię `if ($false) { Report -Name 'window-class-zero' -Ok $true }` i biegnie z `-NoDesktop` w pwsh, then exit 1 i `CASE FAIL nodesktop-cases-in-branch` z `window-class-zero` w linii detalu, a ta sama kopia bez tej linii daje `CASE PASS nodesktop-cases-in-branch` (inne przypadki kopii nie są oceniane: kopia nie ma `src\`, którego czyta `check-browser-arguments-match-source`); when w kopii `save-evidence-record` przechodzi z `$desktopCases` do `$deferredEdgeCases`, then test mapy z `-ToolsDir` kopii (mapa repo, inwentarz `3.20-merge-gate`) daje exit 1 i jedyną linię FAIL `desktop:check-checks-module#save-evidence-record` z `has no case`; when `fetch-interceptor-live-cleanup` przechodzi do `$desktopCases`, then jedyna linia FAIL to `desktop:check-checks-module#fetch-interceptor-live-cleanup` z `has no item`; test mapy z `-ToolsDir` kopii bez zmian: exit 0; folder usunięty.
- Given ta sama gałąź, when `tools/run-gates.ps1 -SelfTest` biegnie w pwsh (krok bramki uruchamia go też przez `RunGatesSelfTestTests`), then exit 0, `SELFTEST PASS (44 cases)`, `PASS selftest` dla każdego przypadku z tabeli „bramka”, brak `deferred-skip`.
- Given ta sama gałąź, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w 5.1 i w pwsh, then exit 0, `SELFTEST PASS: 118 cases`, `PASS` dla każdego przypadku z tabeli „mapa”, brak `PASS desktop-case-item-not-judged`; when test mapy biegnie na mapie repo z inwentarzem `%TEMP%\mediastation-briefs\3.20-merge-gate\inventory` w obu edycjach, then exit 0, `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`.
- Given kopia `tools\` i `tests\*.cs` w folderze tymczasowym (ten sam układ), when w kopii `test-coverage-map.ps1` znika reguła „przypadek bez pozycji” i biegnie `-SelfTest` w pwsh, then exit 1, `SELFTEST FAIL` i wśród linii `FAIL desktop-case-without-item` oraz `FAIL desktop-case-moved-to-desktop`; kopia bez mutacji exit 0; folder usunięty.
- Given ta sama gałąź, when sprawdzić bajty zmienionych plików, then `.ps1`, `.cs`, mapa i schemat bez BOM, CRLF, tylko ASCII; `deferred-work.md` i ADR bez BOM, LF; when `git diff 3f4a9c496554443c8ade87eb0e6f1d4a82add098 --stat`, then zmienione są tylko pliki z Tasks i ten plan.
- Given biegi z AC 1 i 4, when porównać czas z biegami planu (check: 35,9 s pwsh, 39,6 s 5.1; test mapy 5,1 s pwsh; `-SelfTest` mapy 28,0 s pwsh, 35,9 s 5.1 z planu 3.20), then wzrost jest zapisany; wzrost ponad 3 s na bieg checku albo testu mapy i ponad 15 s na `-SelfTest` plan zapisuje dla Epic Leada (nie porażka ticketu).
- Given ta sama gałąź po ostatnim commicie kodu, when bramka biegnie raz ze świeżym `-Ref` (z PowerShell), then `GATE PASS`, `PASS check-checks-module [5.1]` i `[7]`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 failed=0 skipped=30`, `MAP covered=2 live-only=252 gap=31`, `DOTNET passed=6167 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`; `RunGatesScriptTests`, `RunGatesSelfTestTests` i `CoverageMapTestScriptTests` zielone w TRX kroku `dotnet-test`. `FAIL gate-mutex` albo istniejący folder: nowy `-Ref`. Gdy `master` zmienił inne liczby, plan zapisuje różnicę z powodem.

## Implementation Notes

Dev 3.21, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-05. Kod: commit `f81c794ad2e5eaaf6322b8c8dffc95f4e2998188` (zmiana) i `05108cbdb2f83be1e02b994c26c9553741326650` (poprawki z przeglądu). Dokumenty (DW-419, ADR, ten plan): osobny commit po nich.

**Pliki:** `tools/check-checks-module.ps1`, `tools/run-gates.ps1`, `tools/test-coverage-map.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `CoverageMapTestScriptTests.cs` (commit kodu); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-419 `done`), `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` (linia `Wykonanie`), ten plan.

**Decyzje (auto), dev:**
- Reguła AST w checku to funkcja `Get-NoDesktopBranchProblems -Ast` z trzema pomocnikami: `Get-NoDesktopCondition` (`plain` dla `$NoDesktop`, `not` dla `-not $NoDesktop` i `!$NoDesktop`), `Test-InNoDesktopBranch` (idzie po przodkach wywołania; ciało klauzuli `not`, klauzula `elseif` o indeksie 1 lub więcej albo `else` po pierwszej klauzuli `plain`) i `Get-ConstantStringList` (literał `@(...)` stałych łańcuchów, `$null` dla zmiennej albo wyrażenia). Wywołanie `Report -Name` czytane z AST (`-Name 'x'` i `-Name:'x'`), nazwa porównywana ordinalnie.
- Przypadek `nodesktop-branch-rule` ma 13 źródeł: 11 z I/O Matrix (`not-branch` ... `missing-list`) i 2 z przeglądu (`empty-desktop-list`, `typed-and-scoped`). Każde ma oczekiwaną liczbę problemów (0 albo 1 i więcej) i cytowaną nazwę, którą problem ma pokazać (`"a"`, `"b"`); źródło ze błędem składni to zły wynik; detail FAIL nazywa źródło i jego problemy.
- Test mapy: `Read-TopLevelList` (jedna logika deklaracji dla `$Steps` i `$desktopCases`: parametry nazwa zmiennej, słowo tekstu `step`/`case`, `-NotEmpty`) i `Get-CheckDeclarations` (jeden `ParseFile` na plik; zwraca wynik kroków i `Cases`). Teksty FAIL `$Steps` zostały bajt w bajt (szablony z `${0}`). Check ze złą deklaracją `$desktopCases` trafia do `$skippedCases`, osobno od `$skipped` kroków. Reguła `run` dla `desktop:check-<check>#<case>` używa `$desktopCasePattern` i tego samego tekstu co dla `<check>#<step>`.
- `deferred` w linii `CHECKS`: suma `Deferred` obu biegów `$noDesktopCheck` albo `n/a`, gdy któryś bieg nie ma liczby (jak `desktopExcluded`); `deferred` większe od 0 nie jest FAIL. Brak linii `DEFERRED` to FAIL kroku z powodem `no line "DEFERRED excluded=<n>" in the log`; liczby się wtedy nie porównuje.
- ADR zapisany w LF w całym pliku (kopia robocza miała CRLF z `core.autocrlf`; indeks ma LF; diff to dwie dodane linie).
- Przypadek `desktop-case-item-not-judged` zastąpiło 14 przypadków z tabeli „mapa” (5 `copy`, 9 `fixture`), razem 105 - 1 + 14 = 118; self-test bramki: `deferred-skip` stał się `deferred-count-mismatch`, dochodzi `no-deferred-line` (44).
- Bez `$Steps`, linii `STEP` i `$ExcludedSteps` w `check-checks-module.ps1` (AD-22; bez zmian). Linie `SKIP` szły już przez `Write-CaseResult` (3.4).

- Poprawki z przeglądu (commit `05108cbdb2f83be1e02b994c26c9553741326650`): reguła AST czyta deklarację tak samo jak test mapy (bloki begin, process i end, zmienna z typem, przedrostek `script`, `global` albo `local`, bez słowa nagiego); sondy sprawdzają cytowaną nazwę, dwa nowe źródła i błąd składni; tekst detalu `nodesktop-branch-rule` ma prawdziwy podział linii; potykacz w `RunGatesScriptTests` czyta listę także w jednej linii (`@()`), co dodaje piąty wiersz `[Theory]` (`l3-and-empty-list-in-one-line`) i daje `DOTNET passed=6168` zamiast 6167 z planu.

**Zdarzenie w trakcie (poprawione):** moje narzędzia do łatek uszkodziły `tools/check-checks-module.ps1` (`sed -i` zdjął znaki CR, a skrypt poprawki skleił trzy linie komentarza nagłówka znakami `` `n ``; w dwóch tekstach detalu został `` `\n ``). Wykryłem to przy czytaniu diffu (`3.21-dev-diff.patch`). Plik poprawiony, bajty sprawdzone (CRLF, ASCII), commit kodu zmieniony przez `--amend` (SHA z `00998ce5acd0` na `f81c794ad2e5eaaf6322b8c8dffc95f4e2998188`), pierwszy bieg bramki (`3.21-dev-test-11.log`, folder `3.21-dev-1-gate`) przerwałem ręcznie i uruchomiłem od nowa jako `3.21-dev-2`. Wyniki w „Record of the runs” dotyczą kodu po poprawce, poza biegami oznaczonymi „przed poprawką” (zmiana dotyczyła tylko komentarzy i detalu FAIL).

**Liczby po zmianie (zmierzone na ALDER):**

| Co | Przed | Po (zmierzone) |
|---|---|---|
| check `-NoDesktop` | 166 `CASE PASS`, 15 `SKIP`, `NODESKTOP excluded=15`; 35,9 s (pwsh), 39,6 s (5.1) | 167 `CASE PASS`, 8 `SKIP ...: -NoDesktop` + 7 `SKIP ...: deferred DW-409`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`; 35,2 s (pwsh), 41,5 s (5.1): +1,9 s na 5.1, -0,7 s na pwsh |
| mapa | 277 pozycji, `MAP covered=2 live-only=244 gap=31`; 5,1 s (pwsh) | 285 pozycji, `MAP covered=2 live-only=252 gap=31`; 5,2 s (pwsh), 6,2 s (5.1) |
| `-SelfTest` mapy | `SELFTEST PASS: 105 cases`; 28,0 s (pwsh), 35,9 s (5.1) | `SELFTEST PASS: 118 cases`; 30,1 s (pwsh), 39,8 s (5.1): +2,1 s i +3,9 s |
| `-SelfTest` bramki | `SELFTEST PASS (43 cases)`; 246,4 s (pwsh) | `SELFTEST PASS (44 cases)`; 264,2 s (pwsh, bieg sam, `3.21-dev-test-10.log`): **+17,8 s, ponad 15 s; dla Epic Leada, nie porażka ticketu** (jeden przypadek więcej i dłuższy stub: 8 + 7 linii `SKIP` w 14 krokach) |
| bramka | `CHECKS ... desktopExcluded=30`, `RUNNER check passed=1346`, `DOTNET passed=6162`, `PASS check-checks-module [5.1] 39.7 s`, `[7] 35.8 s`, `coverage-map 4.8 s` | ostatni bieg (kod `05108cbdb2f83be1e02b994c26c9553741326650`): `GATE PASS`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 failed=0 skipped=30`, `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110` (6167 z planu + 1 wiersz `[Theory]` z przeglądu), `RUNNER selftest passed=5120`, `MAP covered=2 live-only=252 gap=31`; `check-checks-module [5.1] 93,3 s`, `[7] 65,9 s`, `coverage-map 11,4 s`. Ten bieg był wolniejszy niż poprzedni (`selftests 754 s` wobec `592 s`; poprzedni bieg: `[5.1] 43,2 s`, `[7] 38,6 s`), więc czasów kroków z niego nie porównuję z bazą |

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 30 findings — high 0, medium 1, low 20, false 9, maybe-false 0
- findings:
  - `[low]` `[patch]` Blind Hunter: detail of `nodesktop-branch-rule` is a single-quoted string, so `` `n `` prints literally — jedna linia z `` `n `` zamiast listy; poprawione: łańcuch w cudzysłowie (`` "misjudged sources:`n" ``).
  - `[low]` `[patch]` Blind Hunter: the rule in the check and `Read-TopLevelList` of the map test disagree on a typed variable, on the prefix `private` and on a bare word — realne (reguła czytała tylko `EndBlock`, bez `[string[]]$x`, z `private`, ze słowem nagim); poprawione: te same bloki, ten sam przedrostek, bez słowa nagiego; sonda `typed-and-scoped`.
  - `[low]` `[patch]` Blind Hunter: probes miss `$desktopCases is empty`, `$script:` / typed assignment — poprawione: sondy `empty-desktop-list` i `typed-and-scoped`; `Report -Name $variable` i `elseif (-not $NoDesktop)` bez nowej sondy (nazwa nie-stała jest poza regułą z założenia, zob. Edge Case Hunter, trzeci wiersz).
  - `[low]` `[patch]` Blind Hunter: the probe loop discards syntax errors (`ParseInput(..., [ref]$null, [ref]$null)`) — poprawione: błąd składni źródła to zły wynik sondy, liczba błędów w detalu.
  - `[low]` `[patch]` Blind Hunter: regex of `DeferredListProblem` needs `)` at column 0, so `$deferredEdgeCases = @()` in one line reads as no list — poprawione: regex `(?m)^\$deferredEdgeCases = @\(([^)]*)\)`, piąty wiersz `[Theory]` `l3-and-empty-list-in-one-line`.
  - `[false]` `[reject]` Blind Hunter: the trip wire runs in one direction only (step removed, list empty) — obalone: `The_allowed_skip_reasons_are_one_list_and_the_place_of_the_edge_runner_is_in_the_script` zapewnia, że kroku `npm-test-edge` jeszcze nie ma, i pada, gdy epic go doda (wtedy zmienia ten test i dodaje przypadki).
  - `[low]` `[reject]` Blind Hunter: the 7 Edge cases have no map item and a run of the 8 desktop items without `-NoDesktop` also runs the red Edge cases — zamiar planu i ADR (przypadki Edge bez pozycji `desktop:`, czerwień zna tylko DW-409; seed `-DesktopOnly` to praca epic-zywy-bieg-raz-na-epike); intencja to wyklucza.
  - `[low]` `[reject]` Blind Hunter: notation `desktop:<check>#<case>` and `desktop:check-<check>#<case>` mixed in the schema — kosmetyka; ta sama mieszanka jest w tym pliku od 3.20, a `<check>` w obu formach to ten sam plik `check-...`.
  - `[low]` `[reject]` Blind Hunter: the schema allows an empty `$desktopCases` while the check's rule reports it as a problem; `$desktopCases` reader is a second copy — oba zachowania są w planie (test mapy: pusta lista dozwolona; check: lista pulpitu niepusta); logika `$Steps` i `$desktopCases` w teście mapy jest jedna (`Read-TopLevelList`), a reguła checku to osobny skrypt z założenia.
  - `[false]` `[reject]` Blind Hunter: no check of other readers of the `CHECKS` line — obalone: `git grep` po `desktopExcluded` i `CHECKS runs=` poza `_bmad-output` trafia tylko w `tools/run-gates.ps1`, `RunGatesScriptTests.cs` i ADR (opis historyczny).
  - `[false]` `[reject]` Blind Hunter: DW-419 and the ADR cite a commit that cannot contain its own hash — obalone: cytowane commity to commity kodu, a dokumenty są w późniejszym commicie.
  - `[low]` `[patch]` Blind Hunter: the new DW-419 `Update` is one long paragraph against the STE standard — poprawione: krótkie zdania, jedno twierdzenie w zdaniu.
  - `[low]` `[patch]` Edge Case Hunter: the regex of `DeferredListProblem` fails for `@()` in one line — ten sam korzeń co wiersz 5 Blind Huntera; poprawione tą samą zmianą.
  - `[medium]` `[patch]` Edge Case Hunter: probe `mention` values `a` and `b` are checked with `Contains`, and any problem text contains those letters (`branch`) — realne, sonda nie odróżniała problemu nazwy `a` od `b`; poprawione: `mention` to `"a"` i `"b"` w cudzysłowach, jak w tekstach problemów.
  - `[false]` `[reject]` Edge Case Hunter: a `Report` call with a non-constant name is skipped silently — obalone: plik ma celowo takie wywołania (`Report -Name "dpad-files-found (...)"`), więc problem dla każdego z nich dałby czerwień; listy mają tylko stałe nazwy z założenia.
  - `[low]` `[patch]` Edge Case Hunter: lists in a `begin` or `process` block (the map test reads them, the check reads `EndBlock` only) — ten sam korzeń co wiersz 2 Blind Huntera; poprawione.
  - `[low]` `[patch]` Edge Case Hunter: `$private:desktopCases` accepted by the check, not by the map test — ten sam korzeń co wiersz 2 Blind Huntera; poprawione.
  - `[low]` `[patch]` Edge Case Hunter: a bare word item is a literal for the check and not for the map test — ten sam korzeń co wiersz 2 Blind Huntera; poprawione.
  - `[false]` `[reject]` Edge Case Hunter: a check file with an invalid name skips the cases but its `desktop:` items get "no case" — obalone: id `desktop:<check>#<case>` ma `<check>` z wzorca `check-[a-z0-9-]+`, a plik o złej nazwie nie pasuje do takiego id, więc kaskady nie ma.
  - `[low]` `[reject]` Edge Case Hunter: the evidence line of the ADR still shows `NODESKTOP excluded=15` and `desktopExcluded=30` — kosmetyka; to dowód z dnia decyzji (opis historyczny), a plan każe zostawić decyzję bez zmian i dopisać linię `Wykonanie`.
  - `[low]` `[patch]` Edge Case Hunter (claim): detail of `nodesktop-branch-rule` prints `` `n `` literally — ten sam korzeń co wiersz 1 Blind Huntera; poprawione.
  - `[low]` `[reject]` Verification Gap: the syntax-error path of the `$desktopCases` bijection has no case — skutek to szum w liniach FAIL, nie zły werdykt; nowy przypadek zmieniłby liczbę 118 z planu, a regresja jest mało prawdopodobna; bez zmian.
  - `[false]` `[reject]` Intent Alignment: `desktopExcluded=16 deferred=14` is asserted in the self-test only from stub constants — obalone: bieg bramki (`3.21-dev-test-16.log`) wypisuje te liczby z prawdziwych list `check-checks-module.ps1`.
  - `[low]` `[reject]` Intent Alignment: no test pins the 7 names of `$deferredEdgeCases` — liczbę 7 trzyma bieg `-NoDesktop` (`DEFERRED excluded=7`) i AC 1; test z liczbą 7 pękłby przy opróżnieniu listy, które ADR przewiduje.
  - `[false]` `[reject]` Intent Alignment: the trip wire on the real tree only asserts that the list exists — obalone: tak ma być, bo kroku `npm-test-edge` jeszcze nie ma; czerwień pokazuje `[Theory]` (wiersz `l3-and-names`).
  - `[low]` `[reject]` Intent Alignment: the negative cases of the AST rule run on probe sources, not on a mutated real file — AC 2 pokazuje mutację prawdziwego pliku (`3.21-dev-neg.log` i `3.21-dev-neg-2.log`: `window-class-zero` poza gałęzią daje `CASE FAIL nodesktop-cases-in-branch`).
  - `[low]` `[reject]` Intent Alignment: the swap cases of the map test run on fixtures — AC 2 pokazuje przeniesienie `save-evidence-record` i `fetch-interceptor-live-cleanup` między listami prawdziwego pliku (jedna linia FAIL w każdym).
  - `[low]` `[reject]` Intent Alignment: the old `Dowód` line of the ADR describes the state before the split — to samo co wiersz ADR Edge Case Huntera; opis historyczny.
  - `[false]` `[reject]` Intent Alignment: the commit cited in DW-419 and the ADR cannot be confirmed from the diff — obalone: commity istnieją w gałęzi (`git log`), a dokumenty cytują commity kodu.
  - `[false]` `[reject]` Intent Alignment: the behaviour in both editions (5.1 and pwsh) is not visible in the diff — obalone: biegi `-NoDesktop` w obu edycjach (`3.21-dev-test-14.log` pwsh, `3.21-dev-test-17.log` 5.1) i `-SelfTest` mapy w obu edycjach przechodzą.

## Design Notes

**Decyzje (2026-12-05 (auto), Plan 3.21, ran on ALDER):**
- **Bez `$Steps` w tym checku.** Brief powtarza regułę epiki („`$Steps`, linie `STEP`, pozycje mapy dla kroków, usunąć `$ExcludedSteps`”). `check-checks-module` to czysty check z tabeli bramki, nie żywy check: AD-22 mówi wprost „`check-checks-module.ps1` nie deklaruje `$Steps`”, a jego pozycje mapy to `desktop:check-checks-module#<przypadek>` z linii `CASE` (L5). `$ExcludedSteps` w pliku nie ma. Część „pozycje mapy” tej reguły wykonują pozycje `desktop:` przypadków.
- **`Write-CaseResult` już jest.** Linie `SKIP` idą przez `Write-CaseResult` od 3.4 (linia 175, gałęzie Edge 1465–1466); ticket nie wymaga tu zmiany poza nowymi powodami. Strażnik: brak `Write-Host 'CASE` i `Write-Output 'CASE` w pliku (dev sprawdza grepem).
- **Brak linii `DEFERRED` to FAIL kroku** (AD-20: „Brak linii końcowej to FAIL kroku”; ticket verify 3). Dziś bramka czyta brak jako 0 (3.6); po podziale check zawsze drukuje obie linie pod `-NoDesktop`, więc brak to błąd checku.
- **Strażnik gałęzi w checku, bijekcja w teście mapy.** Ticket: „wywołanie przypadku poza gałęzią `-NoDesktop` daje FAIL testu AST” i „test mapy czyta pulpit tylko z literału `$desktopCases`”. Reguła gałęzi to przypadek check-checks-module (AST własnego pliku, jak dzisiejsze reguły AST tego checku), bo dotyczy obu list i wywołań `Report`, których test mapy nie zna. Test mapy czyta tylko `$desktopCases` (ogólnie: każdy `check-*.ps1` z tą deklaracją), więc przypadek przeniesiony między listami daje FAIL bijekcji w obie strony. Odrzucone: reguła gałęzi w teście mapy (test mapy zna tylko listę pulpitu i mapę) i lista odroczona w mapie (ADR: Edge headless bez pozycji `desktop:`).
- **Potykacz w teście xUnit** (`RunGatesScriptTests`, ADR: „test tekstu bramki pada, gdy krok L3 jest w tabeli, a lista odroczona ma nazwę”). Decyzja w czystej metodzie z `[Theory]`, bo dziś kroku L3 nie ma i `[Fact]` na prawdziwych plikach nie pokazuje czerwieni.
- **`run` pozycji przypadków** = `tools/check-checks-module.ps1`: bieg bez `-NoDesktop` wykonuje przypadki pulpitu. Seed `-DesktopOnly` (AD-22) dodaje epic-zywy-bieg-raz-na-epike; zmiana `run` nie zmienia `id`. Bieg bez `-NoDesktop` uruchamia też przypadki Edge (czerwone, DW-409): to sprawa skryptu żywego biegu.
- **Status pozycji** (reguła 3.8–3.20): `covered` tylko przy teście bez pulpitu z całą obserwacją pozycji. Każdy z 8 przypadków obserwuje prawdziwy zrzut ekranu, prawdziwe okno WinForms albo rozmiar ekranu z WMI. Wszystkie `live-only`; `gap` odrzucony (brak drogi bez sesji pulpitu).
- **Liczby po zmianie** (wyliczone, nie zmierzone): `desktopExcluded` = 8 × 2 = 16, `deferred` = 7 × 2 = 14, `RUNNER check skipped` = 15 × 2 = 30 (bez zmian), `RUNNER check passed` = 1346 + 2 (jeden przypadek więcej w każdej edycji); `DOTNET passed` = 6162 + 5 (`[Fact]` i 4 wiersze `[Theory]`); mapa 285 pozycji, `live-only` 244 + 8 = 252.
- **Czas bramki:** bez nowego kroku. Przyrost: reguła gałęzi to jeden AST już parsowanego pliku (ułamek sekundy); `-SelfTest` mapy +14 przypadków (5 `copy`, 9 `fixture`, szacunek +2–4 s na edycję w kroku `dotnet-test`); self-test bramki +1 przypadek (ok. +5 s). Mapa parsuje każdy plik raz, więc czytanie `$desktopCases` nie dodaje parsowania.

**Pozycje mapy** (`status` `live-only`; `run` każdej: `tools/check-checks-module.ps1`; `reason` dokładnie ten tekst; kolejność tabeli):

| id | `reason` |
|---|---|
| `desktop:check-checks-module#save-evidence-record` | Save-Evidence without a window takes a real screenshot of the desktop and writes the record with the PNG on disk; no test without the desktop does this |
| `desktop:check-checks-module#save-evidence-passthru` | Save-Evidence with -PassThru takes a real screenshot and returns the record with the path of the PNG; no test without the desktop does this |
| `desktop:check-checks-module#save-evidence-physical-pixels` | compares the size of a real screenshot with the display mode of the real video controller from WMI (physical pixels, DW-76, DW-120); no test without the desktop does this |
| `desktop:check-checks-module#save-evidence-on-problem` | Save-Evidence takes a real screenshot into a folder that is not there and gives the failure to OnProblem; no test without the desktop does this |
| `desktop:check-checks-module#save-evidence-window` | a real minimized WinForms window of the check: Save-Evidence reads alive, iconic, visible and the geometry of its handle; no test without the desktop does this |
| `desktop:check-checks-module#window-class-own-window` | Get-WindowClass of the real WinForms window of the check (WindowsForms10.*); no test without the desktop does this |
| `desktop:check-checks-module#window-class-zero` | Get-WindowClass of the zero handle and of the handle of the real WinForms window after it is gone; no test without the desktop does this |
| `desktop:check-checks-module#save-evidence-window-gone` | Save-Evidence on the handle of the real WinForms window after it is gone: not alive, not iconic, not visible; no test without the desktop does this |

**Kody wyjścia przed i po:** check 0/1 bez zmian; test mapy 0/1 bez zmian (nowe linie FAIL bijekcji przypadków i deklaracji); bramka 0/1 bez zmian (nowy powód FAIL kroku `check-checks-module`: brak `DEFERRED`).

**Liczby** (przed: biegi planu na `3f4a9c4` i `3.20-merge-gate.log`; „po” wypełnia dev):

| Co | Przed | Po (plan) |
|---|---|---|
| check `-NoDesktop` | 166 `CASE PASS`, 15 `SKIP` (wszystkie `-NoDesktop`), `NODESKTOP excluded=15`, bez `DEFERRED`; 35,9 s (pwsh), 39,6 s (5.1) | 167 `CASE PASS`, 8 + 7 `SKIP`, `NODESKTOP excluded=8`, `DEFERRED excluded=7` |
| mapa | 277 pozycji, `MAP covered=2 live-only=244 gap=31`; test 5,1 s (pwsh) | 285, `MAP covered=2 live-only=252 gap=31` |
| `-SelfTest` mapy | `SELFTEST PASS: 105 cases` | `SELFTEST PASS: 118 cases` |
| `-SelfTest` bramki | `SELFTEST PASS (43 cases)` | `SELFTEST PASS (44 cases)` |
| bramka | `CHECKS runs=14 failed=0 desktopExcluded=30`, `RUNNER check passed=1346 failed=0 skipped=30`, `DOTNET passed=6162 ... desktopExcluded=110`, `RUNNER selftest passed=5120`, `PASS check-checks-module [5.1] 39.7 s`, `[7] 35.8 s`, `coverage-map 4.8 s` | `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 ... skipped=30`, `DOTNET passed=6167 ...`, `MAP ... live-only=252 ...` |

## Verification

Verification stage: off (`verification stage off`). Live checks: off.

**Commands:** (każde z kodem wyjścia i commitem w planie; pełne wyjście każdego biegu testów do `%TEMP%\mediastation-briefs\3.21-dev-test-<k>.log`, każdy czerwony test w planie)
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `powershell` -- expected: AC 1 (czas).
- Jednorazowy skrypt kopii (`%TEMP%\mediastation-briefs\3.21-neg.ps1`, log `3.21-dev-neg.log`): trzy mutacje z AC 2 i kopia bez zmian -- expected: AC 2.
- `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: AC 3.
- `pwsh` i `powershell ... tools/test-coverage-map.ps1 -SelfTest`; to samo z `-InventoryDir %TEMP%\mediastation-briefs\3.20-merge-gate\inventory` -- expected: AC 4 (czas).
- Jednorazowy skrypt mutacji testu mapy (`%TEMP%\mediastation-briefs\3.21-mutations.ps1`, log `3.21-dev-mutations.log`) -- expected: AC 5.
- `grep` w `tools/check-checks-module.ps1`: brak `Write-Host 'CASE`, `Write-Output 'CASE` i `nodesktop-cases-named` -- expected: Design Notes („`Write-CaseResult` już jest”).
- Bajty i zakres: `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <pliki>`; `git diff 3f4a9c496554443c8ade87eb0e6f1d4a82add098 --stat` -- expected: AC 6.
- Bramka raz, po ostatnim commicie kodu, z PowerShell: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.21-dev-1 *> $env:TEMP\mediastation-briefs\3.21-dev-test-<k>.log` (folder `3.21-dev-1-gate` nie istnieje przed biegiem, DW-421; przy `FAIL gate-mutex` albo istniejącym folderze następny numer `-Ref`) -- expected: AC 8. Krok `dotnet-test` bramki to jedyny `dotnet test` (`--filter "Category!=Desktop"`); w nim `RunGatesScriptTests`, `RunGatesSelfTestTests` (44), `CoverageMapTestScriptTests` (118). Przed bramką, po zmianie `.cs`, wolno raz: `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~RunGatesScriptTests|FullyQualifiedName~CoverageMapTestScriptTests)&Category!=Desktop"`.

**Live (not-applicable: live checks off):**
- `tools/check-checks-module.ps1` bez `-NoDesktop` (8 przypadków pulpitu, każda pozycja `desktop:check-checks-module#<przypadek>` z linii `CASE`): `not-applicable`, powód `live checks off`.
- Przypadki Edge headless `fetch-interceptor-live-*` poza bramką: `not-applicable`, powód `live checks off` (i DW-409).

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, na `3f4a9c496554443c8ade87eb0e6f1d4a82add098`):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 3f4a9c496554443c8ade87eb0e6f1d4a82add098 HEAD` | 0 | worktree na bazie; drzewo czyste po `git add --refresh -- .`; gałąź `ticket/3.21-podzial-list-nodesktop-w-check-checks-module-i` |
| `powershell -NoProfile -Command "$env:COMPUTERNAME; (Get-CimInstance Win32_BaseBoard).Product; (Get-CimInstance Win32_ComputerSystem).Model"` | 0 | `ALDER`, `B760 Pro RS/D4`, `B760 Pro RS/D4` |
| `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.21-plan-test-1.log`) | 0 | 166 `CASE PASS`, 0 `CASE FAIL`, 15 `CASE SKIP ...: -NoDesktop`, `NODESKTOP excluded=15`, `All module cases passed.`, 35,9 s |
| to samo w `powershell` (`3.21-plan-test-2.log`) | 0 | jw., 39,6 s |
| `pwsh ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.20-merge-gate\inventory` (`3.21-plan-test-3.log`) | 0 | `MAP covered=2 live-only=244 gap=31`, `MAPTEST PASS`, 5,1 s |
| `pwsh ... tools/run-gates.ps1 -SelfTest` (`3.21-plan-test-4.log`) | 0 | `SELFTEST PASS (43 cases)`, 0 linii `FAIL selftest`, 246,4 s |
| `Grep` `(Write-Host\|Write-Output) .CASE ` w `tools/check-checks-module.ps1` | 0 | brak trafień (linie `CASE` tylko przez `Write-CaseResult`) |
| odczyt `%TEMP%\mediastation-briefs\3.20-merge-gate.log` (bramka scalająca 3.20, baza) | 0 | `GATE PASS`, `CHECKS runs=14 failed=0 desktopExcluded=30`, `RUNNER check passed=1346 failed=0 skipped=30`, `DOTNET passed=6162 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `MAP covered=2 live-only=244 gap=31` |
| `Select-String` `$desktopCases`, `$deferredEdgeCases`, `ExcludedSteps`, `$Steps` w `tools/*.ps1` | 0 | `$desktopCases` tylko w `check-checks-module.ps1` (10 trafień); `$deferredEdgeCases`, `ExcludedSteps`, `$Steps` w nim: 0 |

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4, Windows 11 Home; kod na `f81c794ad2e5eaaf6322b8c8dffc95f4e2998188`, o ile nie napisano inaczej; pełne wyjście w `%TEMP%\mediastation-briefs\3.21-dev-test-<k>.log`; czerwonych testów brak):**

| Polecenie (jak uruchomione) | Exit | Wynik |
|---|---|---|
| `git merge-base --is-ancestor 3f4a9c496554443c8ade87eb0e6f1d4a82add098 HEAD` | 0 | worktree na bazie |
| `pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/check-checks-module.ps1 -NoDesktop` (`3.21-dev-chk-1.log`, przed poprawką komentarzy; po niej `3.21-dev-test-12.log`) | 0 | 167 `CASE PASS`, 0 `CASE FAIL`, 8 `SKIP ...: -NoDesktop`, 7 `SKIP ...: deferred DW-409`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`, `CASE PASS nodesktop-cases-in-branch` i `nodesktop-branch-rule`, bez `nodesktop-cases-named`, 35,2 s |
| to samo w `powershell` (`3.21-dev-test-6.log`, przed poprawką komentarzy) | 0 | jw., 41,5 s |
| `pwsh ... tools/run-gates.ps1 -SelfTest` (`3.21-dev-test-2.log`, pod obciążeniem; `3.21-dev-test-10.log`, sam) | 0 | `SELFTEST PASS (44 cases)`, 44 linie `PASS selftest`, bez `deferred-skip`; 263,2 s i 264,2 s |
| `pwsh ... tools/test-coverage-map.ps1 -InventoryDir %TEMP%\mediastation-briefs\3.20-merge-gate\inventory` (`3.21-dev-test-3.log`) | 0 | `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`, 5,2 s |
| to samo w `powershell` (`3.21-dev-test-9.log`) | 0 | jw., 6,2 s |
| `pwsh ... tools/test-coverage-map.ps1 -SelfTest` (`3.21-dev-test-4.log` pod obciążeniem, `3.21-dev-test-7.log`) | 0 | `SELFTEST PASS: 118 cases`, 14 linii `PASS desktop-case...`, bez `desktop-case-item-not-judged`; 30,1 s |
| to samo w `powershell` (`3.21-dev-test-8.log`) | 0 | `SELFTEST PASS: 118 cases`, 39,8 s |
| `dotnet test tests/MediaStation.Core.Tests --filter "(FullyQualifiedName~RunGatesScriptTests\|FullyQualifiedName~CoverageMapTestScriptTests)&Category!=Desktop"` (`3.21-dev-test-5.log`, przed poprawką komentarzy) | 0 | `total: 33, failed: 0, skipped: 0`, 94,2 s |
| `pwsh ... %TEMP%\mediastation-briefs\3.21-neg.ps1 -Repo <worktree>` (`3.21-dev-neg.log`, przed poprawką komentarzy) | 0 | AC 2: `if ($false) { Report -Name 'window-class-zero' ... }` na najwyższym poziomie: exit 1, `CASE FAIL nodesktop-cases-in-branch` z `window-class-zero` w detalu; kopia bez linii: `CASE PASS nodesktop-cases-in-branch` i `nodesktop-branch-rule`; `save-evidence-record` na liście odroczonej: test mapy exit 1, jedyna linia FAIL `desktop:check-checks-module#save-evidence-record: the item has no case in a $desktopCases declaration`; `fetch-interceptor-live-cleanup` na liście pulpitu: exit 1, jedyna linia FAIL `desktop:check-checks-module#fetch-interceptor-live-cleanup: the case is in $desktopCases of check-checks-module but has no item in the map`; kopia bez zmian: exit 0, `MAPTEST PASS`; foldery usunięte |
| `pwsh ... %TEMP%\mediastation-briefs\3.21-mutations.ps1 -Repo <worktree>` (`3.21-dev-mutations.log`, przed poprawką komentarzy) | 0 | AC 5: kopia bez reguły „przypadek bez pozycji”: exit 1, `SELFTEST FAIL: 3 of 118 cases`, `FAIL desktop-case-without-item`, `FAIL desktop-case-item-case-differs`, `FAIL desktop-case-moved-to-desktop`; kopia bez mutacji: exit 0, `SELFTEST PASS: 118 cases`; foldery usunięte |
| `Grep` `Write-Host 'CASE`, `Write-Output 'CASE`, `nodesktop-cases-named` w `tools/check-checks-module.ps1` | 0 | brak trafień |
| `uv run --no-project python %TEMP%\mediastation-briefs\3.18-bytes.py <8 plików kodu i dokumentów>` | 0 | `.ps1`, `.cs`, mapa i schemat: bez BOM, CRLF, 0 bajtów ASCII-poza; `deferred-work.md` i ADR: bez BOM, LF (ADR 17 linii LF, 0 CRLF), plik DW kończy się `\n` |
| `git diff 3f4a9c496554443c8ade87eb0e6f1d4a82add098 --stat` | 0 | zmienione: 3 pliki `.cs`, 5 plików w `tools/` (check, bramka, test mapy, mapa, schemat), ADR, `deferred-work.md` i ten plan; nic więcej |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.21-dev-1` (`3.21-dev-test-11.log`) | przerwany | przerwany ręcznie po wykryciu uszkodzenia komentarzy (zob. Implementation Notes); folder `3.21-dev-1-gate` usunięty |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.21-dev-2` (`3.21-dev-test-13.log`, kod `f81c794ad2e5eaaf6322b8c8dffc95f4e2998188`, przed poprawkami z przeglądu) | 0 | `GATE PASS`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`; `RUNNER check passed=1348 failed=0 skipped=30`; `RUNNER selftest passed=5120 failed=0 skipped=0`; `RUNNER dotnet passed=3695`, `vitest passed=2452`, `node passed=44`; `MAP covered=2 live-only=252 gap=31`; `DOTNET passed=6167 failed=0 skipped=0 desktopExcluded=110`; `PASS check-checks-module [5.1] 43.2 s` i `[7] 38.6 s`; w `dotnet.jsonl` wszystkie testy `RunGatesScriptTests` (19, w tym 2 nowe metody i 4 wiersze `[Theory]`), `RunGatesSelfTestTests` (1) i `CoverageMapTestScriptTests` (6) są `PASS` |
| `pwsh ... tools/check-checks-module.ps1 -NoDesktop` po poprawkach z przeglądu (`3.21-dev-test-14.log`) i `powershell ...` (`3.21-dev-test-17.log`), kod `05108cbdb2f83be1e02b994c26c9553741326650` | 0 | 167 `CASE PASS`, 0 `CASE FAIL`, `NODESKTOP excluded=8`, `DEFERRED excluded=7`, `CASE PASS nodesktop-cases-in-branch` i `nodesktop-branch-rule` w obu edycjach |
| `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests&Category!=Desktop"` po poprawkach (`3.21-dev-test-15.log`) | 0 | `total: 23, failed: 0, skipped: 0` |
| `pwsh ... %TEMP%\mediastation-briefs\3.21-neg.ps1 -Repo <worktree>` po poprawkach (`3.21-dev-neg-2.log`) | 0 | te same wyniki co przed poprawkami (AC 2): mutacja 1 exit 1 z `window-class-zero` w detalu, kopia bez zmian `CASE PASS`, mutacje 2 i 3 po jednej linii FAIL (`has no case`, `has no item`), kopia testu mapy exit 0, foldery usunięte |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.21-dev-3` (`3.21-dev-test-16.log`, kod `05108cbdb2f83be1e02b994c26c9553741326650`, ostatni commit kodu) | 0 | `GATE PASS`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`; `RUNNER check passed=1348 failed=0 skipped=30`; `RUNNER selftest passed=5120 failed=0 skipped=0`; `MAP covered=2 live-only=252 gap=31`; `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`; `PASS check-checks-module [5.1] 93.3 s` i `[7] 65.9 s`; `PASS coverage-map 11.4 s`; w `dotnet.jsonl` wszystkie testy `RunGatesScriptTests` (19 nazw, wiersze `[Theory]` w polu `rows`), `RunGatesSelfTestTests` (1) i `CoverageMapTestScriptTests` (6) są `PASS` |

**Live (not-applicable: verification stage off):** `tools/check-checks-module.ps1` bez `-NoDesktop` (8 przypadków pulpitu) i przypadki Edge headless `fetch-interceptor-live-*` poza bramką: `not-applicable`, powód `live checks off` (etap weryfikacji wyłączony, `verification stage off`). Nie uruchomiono aplikacji, Edge, testów `Desktop` ani `tools/check-*` na żywo.

Etap planu nie zmienił kodu i nie uruchomił `dotnet test`, bramki, testów `Desktop` ani `check-checks-module.ps1` bez `-NoDesktop`.

## Auto Run Result

Etap planu, status `ready-for-dev` (bmad-build-auto, `3.21 full. Halt after planning.`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3f4a9c496554443c8ade87eb0e6f1d4a82add098`. Plan przeszedł bramkę READY FOR DEVELOPMENT po jednej poprawce (AC 2: kopia `tools\` bez `src\`; rozdzielenie pominięć bijekcji kroków i przypadków); workflow zatrzymał się po planowaniu, jak każe wywołanie. Render skilla dał `[WinError 5]` przy zmianie nazwy; ponowiony przez `tools/render-skill-retry.py` (AGENTS.md).

Decyzje (auto), szczegóły w Design Notes: bez `$Steps` i linii `STEP` w `check-checks-module` (AD-22: czysty check, pozycje `desktop:` z linii `CASE`); linie `SKIP` już idą przez `Write-CaseResult` (3.4); dwie listy (`$desktopCases` 8, `$deferredEdgeCases` 7), linie `NODESKTOP excluded=8` i `DEFERRED excluded=7`; strażnik AST gałęzi `-NoDesktop` dla obu list w checku (zamyka DW-419) w miejscu `nodesktop-cases-named`; bramka: brak `DEFERRED` = FAIL kroku, `CHECKS ... deferred=<n>`, self-test 44 przypadki; test mapy: deklaracja `$desktopCases` z AST, bijekcja `desktop:<check>#<przypadek>`, reguła `run`, self-test 118 przypadków; mapa +8 pozycji `live-only` (`run` `tools/check-checks-module.ps1`); potykacz L3 w `RunGatesScriptTests` (`[Fact]` i `[Theory]`); DW-419 `done`, linia „Wykonanie” w ADR. Bez nowego kroku bramki.

Biegi planu: `%TEMP%\mediastation-briefs\3.21-plan-test-1..4.log` (wszystkie exit 0, czerwonych testów brak).

Etap dev, status `built` (bmad-build-auto, `3.21 full`), 2026-12-05, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `3f4a9c496554443c8ade87eb0e6f1d4a82add098`.

**Zmiana:** `tools/check-checks-module.ps1` ma dwie listy (`$desktopCases`: 8, `$deferredEdgeCases`: 7), linie `NODESKTOP excluded=8` i `DEFERRED excluded=7` i dwa przypadki (`nodesktop-cases-in-branch`, `nodesktop-branch-rule`) z regułą AST gałęzi `-NoDesktop` dla obu list w miejscu `nodesktop-cases-named` (zamyka DW-419). Bramka daje FAIL kroku bez linii `DEFERRED` i drukuje `deferred=<n>` w linii `CHECKS`. Test mapy czyta `$desktopCases` z AST (jeden parse na plik) i robi bijekcję z pozycjami `desktop:check-checks-module#<przypadek>`; mapa ma 8 nowych pozycji `live-only`. `RunGatesScriptTests` ma potykacz listy odroczonej.

**Pliki:**
- `tools/check-checks-module.ps1` — listy, linie `SKIP`, linie końcowe, reguła AST, dwa przypadki, nagłówek.
- `tools/run-gates.ps1` — FAIL bez `DEFERRED`, pole `Deferred`, `deferred=` w `CHECKS`, zaślepki 8 i 7, przypadki self-testu (44), nagłówek.
- `tools/test-coverage-map.ps1` — `Read-TopLevelList`, `Get-CheckDeclarations`, bijekcja przypadków, reguła `run`, 14 przypadków self-testu (118), nagłówek.
- `tools/coverage-map.json` — 8 pozycji `desktop:check-checks-module#<przypadek>`.
- `tools/coverage-map.schema.md` — wiersz `id`, sekcja „Desktop cases of a check”, akapit „Skips”.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `CoverageMapTestScriptTests.cs` — potykacz, `MinimumCases` 44 i 118.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-419 `done` z linią `Update`.
- `tools/adr-gate-nodesktop-skips-headless-edge-cases.md` — linia `Wykonanie`.

**Przegląd (thorough, 4 soczewki):** 30 uwag — high 0, medium 1, low 20, false 9. Poprawione (patch): 1 medium (sonda `mention` bez cytowania) i 11 low w 5 korzeniach (reguła AST czytana jak w teście mapy; sondy i błędy składni; detal z `` `n ``; regex potykacza dla `@()`; styl wpisu DW-419). Odroczone: 0. Odrzucone z powodem: wszystkie pozostałe wiersze w `## Review Triage Log` (9 obalonych, 9 low bez poprawki: zamiar planu i ADR, kosmetyka, opis historyczny, szum bez wpływu na werdykt, dowód w AC 2).

**Follow-up review recommended:** `false` (przeszedł jeden medium; jego korzeń to sonda testowa, bez ryzyka dla kodu produkcyjnego).

**Weryfikacja:** polecenia i wyniki w „Record of the runs”. Ostatni bieg bramki (`-Ref 3.21-dev-3`, kod `05108cbdb2f83be1e02b994c26c9553741326650`): `GATE PASS`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=14`, `RUNNER check passed=1348 failed=0 skipped=30`, `DOTNET passed=6168 failed=0 skipped=0 desktopExcluded=110`, `RUNNER selftest passed=5120`, `MAP covered=2 live-only=252 gap=31`. Różnica wobec planu: `DOTNET passed=6168` zamiast 6167, bo przegląd dodał piąty wiersz `[Theory]` (`l3-and-empty-list-in-one-line`). Przypadki ujemne (AC 2 i AC 5) przez kopie `tools\` w folderze tymczasowym, foldery usunięte. Wszystkie pozycje „Live” to `not-applicable`, powód `live checks off`.

**Zapis dla Epic Leada (nie porażka ticketu):** `-SelfTest` bramki trwa 264,2 s (baza z planu 246,4 s): +17,8 s, ponad 15 s. Pozostałe wzrosty czasu mieszczą się w progach AC 6 (check +1,9 s na 5.1, -0,7 s na pwsh; test mapy +0,1 s; `-SelfTest` mapy +2,1 s i +3,9 s).

**Ryzyka:** bieg `check-checks-module.ps1` bez `-NoDesktop` nie był uruchamiany (live checks off); 7 przypadków Edge headless jest czerwonych poza bramką do poprawki DW-409; reguła AST rozpoznaje tylko stałe nazwy w `Report -Name` (nazwa złożona w czasie biegu jest poza regułą z założenia). Do ręcznego sprawdzenia przez Epic Leada: bramka scalająca na zmergowanym drzewie (`-Ref` nowy, DW-421).
