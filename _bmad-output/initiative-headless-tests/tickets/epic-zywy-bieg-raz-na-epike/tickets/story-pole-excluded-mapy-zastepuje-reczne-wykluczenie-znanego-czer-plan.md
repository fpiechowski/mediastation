---
title: 'Pole excluded mapy zastępuje ręczne wykluczenie znanego czerwonego kroku (DW-439, DW-453)'
type: feature
ticket: '7'
created: '2026-12-13'
status: ready-for-dev
baseline_revision: '8cd48c0b3f518341e0987dfb36604ea6ff9a7707'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** AD-22 mówi, że mapa jest jedynym właścicielem wykluczenia (pole `excluded` daje wynik `excluded`, nie FAIL), ale `tools/live-run.ps1` nie czyta pola `excluded`. Reguła `excluded` ma dwie różne wersje (`Get-MapExclusions`: tylko numerowany krok; schemat i test mapy: każdy krok), `excluded` i `needsPerson` przechodzą przy każdym statusie, a dwa czytniki AST `$Steps` (`check-dpad-verdict` i test mapy) czytają deklarację według różnych reguł (DW-453, DW-439).

**Approach:** Jedna funkcja reguły pozycji, `Get-MapItemExclusion` w `tools/check-netflix-dpad/verdict.ps1`, czytana przez `Get-MapExclusions` (check-netflix-dpad) i przez skrypt biegu (`live-run.ps1` dot-source tego pliku). Skrypt zamienia linię `FAIL` kroku pozycji z `excluded` na wynik `excluded`. Test mapy dopuszcza `excluded` i `needsPerson` tylko przy pozycji `<check>#<krok>` ze statusem `live-only` albo `gap`, a `excluded` w `check-netflix-dpad` tylko na numerowanym kroku (ta sama reguła co `Get-MapExclusions`). Czytnik `$Steps` w `check-dpad-verdict` dostaje regułę testu mapy, a oba czytniki biegną na jednej tabeli przypadków `tools/fixtures/steps-declarations.json` (jak `cdp-targets.json` w 4.21).

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`; sprawdzone 2026-12-13 na starcie planu). Baza `8cd48c0b` (6.1-6.6, 6.22, 6.23 scalone; tryb ścisły powodu włączony domyślnie).
- Recheck na bazie (2026-12-13, `tools/coverage-map.json`): 285 pozycji, `covered` 33, `live-only` 252, `gap` 0; `excluded`: 0 pozycji; `needsPerson`: 5 pozycji, wszystkie `live-only` (`check-browserhost-cdp-reset#3`, `check-netflix-preflight#sound`, `check-home-s10#s10-edge`, `#s10-moonlight`, `#s10-desktop`). Nowa reguła „tylko `live-only` i `gap`” ich nie łamie; prawdziwa mapa zostaje bez zmian.
- Wykluczenie obejmuje cały krok (DW-439). Pole podkroku albo prefiksu problemu nie powstaje.
- Check nadal drukuje `PASS` albo `FAIL` w linii `STEP`. `excluded` jest wynikiem pozycji w skrypcie biegu, nie wynikiem linii.
- Kierunek bezpieczny: każda wątpliwość daje `fail`, nie `excluded`. Pole `excluded` z problemem (zły format, zły status, pozycja `desktop:`) skrypt biegu pomija.
- Nazwy istniejących przypadków `check-dpad-verdict`, testu mapy i `live-run -SelfTest` zostają (nowe przypadki obok). Każdy nowy przypadek ma przypadek ujemny.
- Testy na fałszywych mapach, liniach i tekstach skryptów w pamięci albo w folderze tymczasowym. Żaden test nie pisze do prawdziwego `%LOCALAPPDATA%\MediaStation` (strażnik 5.10).
- Kod, komentarze i wyjście po angielsku, ASCII. Plan i wpisy DW po polsku.

**Never:**
- Bez żywego checku, aplikacji, Edge z oknem i konta Netflix (live checks off). Bez testów `Category=Desktop`, bez `-DesktopOnly`.
- Bez zmiany `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1`, `tools/check-netflix-dpad.ps1`, `tools/run-gates.ps1`, żywych checków, `AGENTS.md` (reguła o znanym czerwonym kroku to wpis 20). Bez nowego kroku bramki.
- Bez pracy wpisów 8, 11-17 (raport, bezczynność, lock, L5, mutex, start biegu).
- Bez pola `excluded` w mapie dla DW-503 (osk F5, dpad 17): to decyzja Epic Leada przed `live_run = true`.

## I/O & Edge-Case Matrix

Skrypt biegu: pozycja `live-only` z `run` A i `excluded: "DW-94"`, linie wywołania A. `excluded` mapowany tylko z „czystej” linii `FAIL` (wynik `fail` bez powodu, stan `line`).

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| FAIL z `excluded` | `STEP 5 FAIL` | `excluded`, powód `DW-94`, dowód `A: STEP 5 FAIL (excluded DW-94)` | brak |
| FAIL bez `excluded` (ujemny) | ta sama pozycja bez pola, `STEP 5 FAIL` | `fail` | brak |
| PASS z `excluded` | `STEP 5 PASS` | `pass` | brak |
| Inny wynik z `excluded` | `STEP 5 COULD-NOT-RUN busy`; `STEP 5 NOT-APPLICABLE needs-person`; brak linii | `could-not-run busy`; `not-applicable needs-person`; `could-not-run no-step-line` | brak |
| Błąd checku albo mapy z `excluded` | `STEP 5 NOT-APPLICABLE` (bez powodu); `STEP 5 NOT-APPLICABLE not-selected`; dwie linie kroku; zły `run` | `fail no-reason`; `fail not-selected`; `fail bad-step-line`; `fail bad-run` | zostaje `fail` |
| `excluded` przy `covered` | pozycja `covered` z `run` A i `excluded`, `STEP 5 FAIL` | `fail` (pole pominięte) | test mapy daje FAIL |
| `excluded` zły format | `excluded: "94"`, `STEP 5 FAIL` | `fail` | test mapy daje FAIL |
| `excluded` z `needsPerson` | pozycja z oboma polami | `not-applicable needs-person` | brak |
| Lista `run` | [A, B]; A `STEP 5 FAIL`, B `STEP 5 PASS` → `excluded DW-94`; A `FAIL`, B `COULD-NOT-RUN busy` → `could-not-run busy`; A `FAIL`, B `STEP 5 NOT-APPLICABLE` → `fail no-reason` | ranga: `fail` > `could-not-run` > `excluded` > `not-applicable` > `pass` | brak |
| `-BreakRule excluded` | reguła `excluded` wyłączona | przypadek `excluded-fail-is-excluded` daje `CASE FAIL`, kod 1 | czerwień |
| Test mapy: status | `excluded` albo `needsPerson` przy `covered`; przy `desktop:` (klasa i przypadek `check-checks-module`) | `FAIL <id>: excluded is allowed only for a live-only or gap item of a check step` (tak samo `needsPerson ...`), kod 1 | czerwień |
| Test mapy: status dobry (ujemny) | `excluded: "DW-1"` albo `needsPerson: true` przy `live-only` i przy `gap` | brak linii `FAIL`, `MAPTEST PASS` | brak |
| Test mapy: dpad numerowany | `excluded` na `check-netflix-dpad#cleanup`; na `check-netflix-dpad#5` | `FAIL check-netflix-dpad#cleanup: excluded of check-netflix-dpad must be on a numbered step (the check reads it at its start)`; `#5` bez linii | czerwień |
| `Get-MapExclusions` | pozycja `check-netflix-dpad#5` z `excluded` i statusem `covered` | problem `check-netflix-dpad#5: excluded is allowed only for a live-only or gap item of a check step` (check kończy się `exit 1`, jak przy innym problemie mapy) | problem mapy |
| Tabela `$Steps` | każdy wiersz `tools/fixtures/steps-declarations.json` | ten sam wynik (`declared`, `steps`, `problem`) z `Read-TopLevelList` (test mapy) i z czytnika `check-dpad-verdict` | czerwień przy różnicy |
| Tabela odróżnia starą regułę | stara reguła `check-dpad-verdict` (tylko EndBlock, dokładny tekst `$Steps`) na tej tabeli | co najmniej jeden wiersz inny dla: begin, process, `$script:Steps`, `[string[]]$Steps` | czerwień, gdy tabela tego nie widzi |

</intent-contract>

## Code Map

- `tools/check-netflix-dpad/verdict.ps1:111-135` -- `Get-MapExclusions -MapText -Steps -Check`: czyta pozycje `<Check>#<krok>` z `excluded`, wymaga numerowanego kroku z `$Steps` i `DW-<n>`. Dopisz `Get-MapItemExclusion -Item` (czysta: `{ Dw; Problem }`) i wołaj ją z `Get-MapExclusions` po sprawdzeniu kroku (kolejność problemów istniejących przypadków bez zmian). `:1` strażnik dot-source: zmień tekst (plik czytają `check-netflix-dpad.ps1` i `live-run.ps1`). `:3-6` nagłówek. `Find-StepExclusion`, `Test-StepCovered`, `Get-DpadVerdict` bez zmian.
- `tools/check-dpad-verdict.ps1:182-188` -- czytnik `$Steps`: `$ast.EndBlock.Statements` i `Left.Extent.Text -ceq '$Steps'`, potem `[scriptblock]::Create(Right.Extent.Text)`. Zastąp funkcją czytnika z regułą `Read-TopLevelList` (bez wykonania tekstu). `:190` lista funkcji z AST: dopisz `Get-MapItemExclusion` (jedna definicja). `:228-234` przypadek `map-list` (prawdziwa mapa). `:332-357` przypadki `map-exclusions:` (`New-MapItem` daje `live-only`): dopisz status. `:1-60` nagłówek z opisem przypadków. Przypadki tego checku są w inwentarzu bramki (runner `check`); mapa dziś nie ma żadnej nazwy `check:check-dpad-verdict#...`.
- `tools/test-coverage-map.ps1:152-214` -- `Get-ItemProblems`: `:190` `excluded`, `:191` `needsPerson` (dziś tylko format). Dopisz regułę statusu (tylko przy ważnym `status`, żeby pozycja bez statusu miała tylko swoją linię; przypadek `needs-person-without-status` `:1350`). Reguła numerowanego kroku dpad: mała tabela na górze skryptu z komentarzem „powtarza regułę `Get-MapExclusions`” (wzór: tabela osk `:106-111`). `:216-275` `Read-TopLevelList` (reguła wzorcowa: bloki begin/process/end, prefiks `script|global|local`, rzutowanie `ConvertExpressionAst`, literał stałych napisów bez bareword, forma id, bez duplikatu, niepusty). `:1237` `Invoke-SelfTest`, `$itemOf`, `$copyCase`; przypadki `excluded-*` `:1306-1307`, `needs-person-*` `:1316`, `:1347-1350`. `:1-64` nagłówek.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs:19-36` -- uruchamia `test-coverage-map.ps1 -SelfTest` w 5.1 i 7; wymaga `SELFTEST PASS: <n> cases` z `n >= MinimumCases`. Nowe przypadki podnoszą `n`; plik bez zmian.
- `tools/live-run/plan.ps1:20` `$script:LiveRunRank` (dodaj `excluded`), `:126-159` `Get-LiveRunStepVerdict` (bez zmian), `:161-170` `Get-LiveRunWorst`, `:177-228` `Get-LiveRunItemResults` (tu mapowanie `excluded` dla każdego werdyktu z `run` pozycji, przed `Get-LiveRunWorst`). `:8-16` komentarz reguł.
- `tools/live-run.ps1:62` `ValidateSet` `-BreakRule` (dodaj `excluded`), `:68-70` import modułu i dot-source `plan.ps1` (dodaj dot-source `check-netflix-dpad\verdict.ps1`), `:1-59` pomoc (usuń `excluded` z listy „NOT in this ticket”, opisz regułę), `:141-147` `New-FakeItem` (dodaj `-Excluded`), `:191` `Invoke-RuleCases`, `:443-451` `Invoke-BreakRuleCases` (`$expected` dostaje `'excluded' = 'excluded-fail-is-excluded'`).
- `tools/check-checks-module.ps1` -- reguły pliku dla każdego `tools/*.ps1` (parsowanie, `module-calls-exported`, brak definicji nazw modułu) obejmują zmienione pliki. Nie definiuj w nich nazw funkcji modułu; wołaj tylko eksportowane. Pliku nie zmieniaj, chyba że jego reguła zabrania dot-source `verdict.ps1` z `live-run.ps1` (wtedy Implementation Notes).
- `tools/coverage-map.schema.md:29-30` -- wiersze `excluded` i `needsPerson`; `:143` reguła starej zmiennej; `:147` ostatni akapit (`excluded` w schemacie od 3.3).
- `tools/fixtures/cdp-targets.json` i `tools/check-checks-module.ps1:2276-2300` -- wzór tabeli przypadków (pola `cases`, `name` `^[a-z0-9-]+$`, sprawdzenie kształtu wiersza).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (UTF-8, LF) -- DW-439 `:4752`, DW-453 `:4913` (numery to wskazówki). Format Update jak DW-436: `Update 2026-12-13 (auto), Amelia (ticket 6.7), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` i linia `status:`.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-netflix-dpad/verdict.ps1` -- `Get-MapItemExclusion -Item`: brak pola `excluded` → `Dw ''`, `Problem ''`; wartość nie jest napisem `^DW-\d+\z` → `Problem 'excluded must be DW-<n>'`; `id` nie jest `<check>#<krok>` (`^check-[a-z0-9-]+#[0-9A-Za-z][0-9A-Za-z-]*\z`) albo `status` nie jest `live-only`/`gap` → `Problem 'excluded is allowed only for a live-only or gap item of a check step'`; inaczej `Dw`. `Get-MapExclusions` woła ją po regule numerowanego kroku z `$Steps` i dodaje problem jako `${id}: <problem>`. Strażnik i nagłówek. -- jeden czytnik reguły dla dpad i skryptu biegu (b).
- [ ] `tools/live-run/plan.ps1` -- ranga `fail` 4, `could-not-run` 3, `excluded` 2, `not-applicable` 1, `pass` 0. W `Get-LiveRunItemResults` (gałąź z `run`): `Get-MapItemExclusion` raz na pozycję; gdy `Dw` niepusty i `Problem` pusty, każdy werdykt `Result 'fail'`, `Reason ''`, `State 'line'` staje się `excluded` z powodem `Dw` i dowodem `<dowód> (excluded <Dw>)`; `$script:LiveRunBrokenRule -ceq 'excluded'` wyłącza to mapowanie. `needsPerson` przed tym (bez zmian). Gałąź bez `run` (`covered`) bez mapowania. Komentarz reguł. -- (a).
- [ ] `tools/live-run.ps1` -- dot-source `check-netflix-dpad\verdict.ps1` po `plan.ps1`; `ValidateSet` z `excluded`; pomoc; `New-FakeItem -Excluded`; przypadki reguł z I/O Matrix (wiersze skryptu biegu): `excluded-fail-is-excluded`, `excluded-missing-fail-is-fail`, `excluded-pass-stays-pass`, `excluded-other-results-stay` (could-not-run, not-applicable, no-step-line), `excluded-check-errors-stay-fail` (no-reason, not-selected, bad-step-line, bad-run), `excluded-on-covered-is-not-applied`, `excluded-bad-dw-is-not-applied`, `excluded-with-needs-person`, `excluded-list-worst` (trzy listy); `break-rule-excluded-is-red`. -- (a), verify (1).
- [ ] `tools/fixtures/steps-declarations.json` -- nowa tabela `{ "cases": [ { "name", "script", "declared", "steps", "problem" } ] }`: co najmniej plain `$Steps = @('1','2')`; `[string[]]$Steps`; `$script:Steps`; `$global:Steps`; `$local:Steps`; `$STEPS` (wielkość liter); w `begin {}`; w `process {}`; tylko w funkcji (brak deklaracji); `$private:Steps` (brak deklaracji, jak dziś `Read-TopLevelList`); dwa przypisania (problem); `$Steps = Get-X` (problem); element bareword (problem); zła forma id (problem); duplikat (problem); `@()` (problem); brak przypisania. `declared`/`steps` jak `Read-TopLevelList` (`Declared`, `Items`), `problem` = `Problems.Count -gt 0`. -- jedna tabela dla dwóch czytników (b).
- [ ] `tools/check-dpad-verdict.ps1` -- czytnik `$Steps` jako funkcja z regułą `Read-TopLevelList` (zwraca `Declared`, `Items`, `Problems`), bez `[scriptblock]::Create`; `extract` kończy się `exit 1`, gdy deklaracja nie jest dobra. Przypadki: `steps-table` (każdy wiersz tabeli, jeden przypadek z listą różnic w szczegółach), `steps-table-old-rule-is-red` (stara reguła na tabeli daje różnicę dla begin, process, `$script:Steps`, `[string[]]$Steps`), `map-exclusions: covered`, `map-exclusions: desktop`, `map-exclusions: gap` (ujemny: wpis), `map-item-exclusion` (wiersze `Get-MapItemExclusion`). `Get-MapItemExclusion` na liście funkcji z AST. Nagłówek. -- (b), verify (2).
- [ ] `tools/test-coverage-map.ps1` -- w `Get-ItemProblems` reguła statusu dla `excluded` i `needsPerson` (tekst z I/O Matrix; tylko przy ważnym `status`); reguła numerowanego kroku dpad (tabela checków, które czytają `excluded` same: `check-netflix-dpad`). W `Invoke-SelfTest`: przypadki `excluded-on-covered`, `excluded-on-desktop-class`, `excluded-on-desktop-case`, `excluded-on-gap` (ujemny), `needs-person-on-covered`, `needs-person-on-desktop-class`, `needs-person-on-gap` (ujemny), `excluded-dpad-not-numbered`, `excluded-dpad-numbered` (ujemny); `steps-table` (`Read-TopLevelList` na każdym wierszu tabeli) i `steps-table-old-rule-is-red`. Nagłówek. -- (c), verify (1), (2).
- [ ] `tools/coverage-map.schema.md` -- wiersze `excluded` i `needsPerson`: tylko pozycja `<check>#<krok>` ze statusem `live-only` albo `gap`; `excluded` wyklucza cały krok; `check-netflix-dpad` przyjmuje go tylko na numerowanym kroku; skrypt biegu: linia `FAIL` → `excluded` (powód `DW-<n>`), `PASS` zostaje `pass`, inne wyniki bez zmian, `fail` błędu checku albo mapy (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) zostaje `fail`; ranga w liście. Teksty nowych linii `FAIL`. Akapit `:147`.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-453: Update z wynikiem (SHA, przypadki) i `status: closed`. DW-439: Update (wykluczenie całego kroku; pole podkroku albo prefiksu nie powstaje: mapa nie ma `excluded`, a pole to zmiana schematu i architektury), `status: open`.

**Acceptance Criteria:**
- Given gałąź ze zmianą, when `tools/live-run.ps1 -SelfTest` biegnie w `powershell` i w `pwsh`, then kod 0, `SELFTEST PASS`, przypadki `excluded-*` i `break-rule-excluded-is-red` `CASE PASS`, a `tools/live-run.ps1 -SelfTest -BreakRule excluded` daje kod 1 i `CASE FAIL excluded-fail-is-excluded`.
- Given gałąź ze zmianą, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w obu edycjach, then `SELFTEST PASS`, a przypadki `excluded-on-*`, `needs-person-on-*`, `excluded-dpad-*`, `steps-table*` `PASS`.
- Given gałąź ze zmianą, when `tools/check-dpad-verdict.ps1` biegnie w obu edycjach, then kod 0 i przypadki `steps-table`, `steps-table-old-rule-is-red`, `map-exclusions: covered`, `map-exclusions: desktop`, `map-exclusions: gap`, `map-item-exclusion`, `map-list` `CASE PASS`.
- Given jedna linia reguły czytnika zmieniona ręcznie (np. `Read-TopLevelList` bez `BeginBlock` albo czytnik `check-dpad-verdict` bez prefiksu `script:`), when biegnie test tego czytnika, then przypadek `steps-table` jest `FAIL` (wynik mutacji zapisany w Implementation Notes, zmiana cofnięta).
- Given `tools/test-coverage-map.ps1` na prawdziwej mapie (krok `coverage-map` bramki), when biegnie, then `MAP covered=33 live-only=252 gap=0` i `MAPTEST PASS` (5 pozycji `needsPerson` `live-only` przechodzi).
- Given `deferred-work.md`, when dev kończy, then DW-453 ma Update i `status: closed`, a DW-439 ma Update i `status: open`.
- Given wspólny `verify` epiki, when dev kończy, then `dotnet test --filter "Category!=Desktop"` zielone, `tools/check-checks-module.ps1 -NoDesktop` zielone w 5.1 i 7, jedna bramka `GATE PASS` z `MAP covered=33 live-only=252 gap=0`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Decyzje (auto), 2026-12-13, plan 6.7:**
- **Jeden czytnik reguły `excluded`:** `Get-MapItemExclusion` w `verdict.ps1`, bo opis (b) łączy skrypt biegu z `Get-MapExclusions` tego pliku. `live-run.ps1` robi dot-source `verdict.ps1`; funkcje dpad w zakresie skryptu biegu nie są wołane. Odrzucone: nowa funkcja w module (moduł poza „Pliki”) i dot-source `live-run/plan.ps1` z `verdict.ps1` (`check-dpad-verdict` czyta pliki dpad z listy `$dpadFiles`).
- **Różnica „numerowany krok” (DW-453):** zostaje w `Get-MapExclusions`, bo werdykt dpad przypisuje podkroki (`13e`) do numerowanego kroku, a zmiana `Test-StepCovered` zmienia `check-netflix-dpad.ps1` (poza „Pliki”). Test mapy dostaje tę samą regułę (tabela jak osk w 6.5), więc mapa, którą dpad odrzuci przy starcie (`exit 1` bez linii `STEP`, DW-451), jest czerwona w bramce. Reguła jest jedna: schemat, test mapy i `Get-MapExclusions` mówią to samo.
- **Status (c):** decyzja ticketu (auto): `excluded` i `needsPerson` tylko przy `live-only` i `gap`, nie przy `covered` i `desktop:`. Pozycja `desktop:` ma status `live-only`, więc reguła sprawdza też formę `id`.
- **Ranga `excluded`:** między `could-not-run` a `not-applicable`. Bieg jest zielony bez `fail` i `could-not-run` (AD-22), więc `excluded` jest zielony; znany czerwony krok niesie więcej informacji niż „nie dotyczy”. AD-22 nie mówi o randze: zdanie dla Winstona w Open handoffu (z punktem (b) Notes epiki z 2026-12-11).
- **Tylko czysta linia `FAIL`:** `fail` z powodem skryptu (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) to błąd checku albo mapy, nie znany czerwony krok, więc zostaje `fail` (kierunek bezpieczny AD-22).
- **Dwa czytniki `$Steps`, jedna reguła, jedna tabela:** jak 4.21 (dwie implementacje, `tools/fixtures/cdp-targets.json`). Czytnik `check-dpad-verdict` nie bierze `Read-TopLevelList` z AST testu mapy, bo funkcja czyta zmienną skryptu (`$stepIdPattern`) i należy do skryptu, który nic nie importuje. Tabela to dane testu (zadanie „plus testy”), nie nowy kod produkcyjny.

**Kształt wyniku pozycji:**

```powershell
[pscustomobject]@{ Id = 'check-fake#5'; MapStatus = 'live-only'; Result = 'excluded'; Reason = 'DW-94'
                   Evidence = 'tools/check-fake.ps1: STEP 5 FAIL (excluded DW-94)' }
```

**Wiersz tabeli `$Steps`:**

```json
{ "name": "script-scope", "script": "$script:Steps = @('1', '2')", "declared": true, "steps": ["1", "2"], "problem": false }
```

**PowerShell 5.1 i 7:** `ConvertFrom-Json` daje pustą tablicę dla `[]` w obu edycjach (komentarz 4.21 w `check-checks-module.ps1:2277`); jeden element listy porównuj przez `@($row.steps)`. Tekst skryptu wiersza parsuj przez `[System.Management.Automation.Language.Parser]::ParseInput`; JSON tabeli ASCII bez BOM.

## Verification

Maszyna: ALDER. Każde polecenie raz (ponownie tylko po zmianie kodu). Pełne wyjście każdego pełnego biegu testów (`dotnet test`, `npm test`) do `%TEMP%\mediastation-briefs\6.7-dev-test-<k>.log`; ścieżka i nazwa każdego czerwonego testu w Implementation Notes. Każde polecenie z kodem wyjścia i SHA.

**Commands:**
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS`, `break-rule-excluded-is-red` `PASS`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule excluded` -- expected: kod 1, `CASE FAIL excluded-fail-is-excluded`.
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- expected: kod 0, `PLAN invocations=32 run=31 skip=1 bad=0` (bez zmiany planu).
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `powershell` -- expected: kod 0, `SELFTEST PASS`.
- `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` i to samo w `powershell` -- expected: kod 0, 0 `CASE FAIL`.
- Mutacja każdego czytnika `$Steps` (jedna linia, ręcznie, potem cofnięta) -- expected: `steps-table` `FAIL` w teście tego czytnika.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `powershell` -- expected: kod 0, 0 `CASE FAIL`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: 0 failed.
- `tools/run-gates.ps1 -Ref 6.7` (w tle, limit co najmniej 45 min, czekaj na `GATE PASS`/`GATE FAIL`) -- expected: `GATE PASS`, `MAP covered=33 live-only=252 gap=0`.
- `git diff --stat` po każdej edycji -- expected: tylko własne linie (pliki CRLF: AGENTS.md, „Known pitfalls”).

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` z pozycją `excluded` na prawdziwym checku -- not-applicable, reason „live checks off” (skrypt bez przełączników i tak kończy się kodem 2 do wpisu 17).
- `tools/check-netflix-dpad.ps1` z mapą z `excluded` (start czyta mapę) -- not-applicable, reason „live checks off”.

## Auto Run Result

Plan (bmad-build-auto, trasa `full`, „Halt after planning”), 2026-12-13, ALDER (B760 Pro RS/D4, Windows 11 Home), baza `8cd48c0b3f518341e0987dfb36604ea6ff9a7707` (`git merge-base --is-ancestor 8cd48c0b HEAD`: kod 0). Live checks off, verification stage off. Etap planu nie uruchomił testów (brak logów `6.7-plan-test-<k>.log`). Recheck mapy na bazie: `excluded` 0, `needsPerson` 5 (wszystkie `live-only`); zapisany w Boundaries. Decyzje (auto) w Design Notes. Gałąź worktree: `worktree/frozen-owl` (zmiana nazwy na `ticket/6.7-...` to sprawa Epic Leada).
