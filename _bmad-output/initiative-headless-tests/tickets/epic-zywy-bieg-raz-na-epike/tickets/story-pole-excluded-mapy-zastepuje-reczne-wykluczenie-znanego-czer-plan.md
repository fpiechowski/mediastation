---
title: 'Pole excluded mapy zastępuje ręczne wykluczenie znanego czerwonego kroku (DW-439, DW-453)'
type: feature
ticket: '7'
created: '2026-12-13'
status: built
baseline_revision: '8cd48c0b3f518341e0987dfb36604ea6ff9a7707'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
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
- [x] `tools/check-netflix-dpad/verdict.ps1` -- `Get-MapItemExclusion -Item`: brak pola `excluded` → `Dw ''`, `Problem ''`; wartość nie jest napisem `^DW-\d+\z` → `Problem 'excluded must be DW-<n>'`; `id` nie jest `<check>#<krok>` (`^check-[a-z0-9-]+#[0-9A-Za-z][0-9A-Za-z-]*\z`) albo `status` nie jest `live-only`/`gap` → `Problem 'excluded is allowed only for a live-only or gap item of a check step'`; inaczej `Dw`. `Get-MapExclusions` woła ją po regule numerowanego kroku z `$Steps` i dodaje problem jako `${id}: <problem>`. Strażnik i nagłówek. -- jeden czytnik reguły dla dpad i skryptu biegu (b).
- [x] `tools/live-run/plan.ps1` -- ranga `fail` 4, `could-not-run` 3, `excluded` 2, `not-applicable` 1, `pass` 0. W `Get-LiveRunItemResults` (gałąź z `run`): `Get-MapItemExclusion` raz na pozycję; gdy `Dw` niepusty i `Problem` pusty, każdy werdykt `Result 'fail'`, `Reason ''`, `State 'line'` staje się `excluded` z powodem `Dw` i dowodem `<dowód> (excluded <Dw>)`; `$script:LiveRunBrokenRule -ceq 'excluded'` wyłącza to mapowanie. `needsPerson` przed tym (bez zmian). Gałąź bez `run` (`covered`) bez mapowania. Komentarz reguł. -- (a).
- [x] `tools/live-run.ps1` -- dot-source `check-netflix-dpad\verdict.ps1` po `plan.ps1`; `ValidateSet` z `excluded`; pomoc; `New-FakeItem -Excluded`; przypadki reguł z I/O Matrix (wiersze skryptu biegu): `excluded-fail-is-excluded`, `excluded-missing-fail-is-fail`, `excluded-pass-stays-pass`, `excluded-other-results-stay` (could-not-run, not-applicable, no-step-line), `excluded-check-errors-stay-fail` (no-reason, not-selected, bad-step-line, bad-run), `excluded-on-covered-is-not-applied`, `excluded-bad-dw-is-not-applied`, `excluded-with-needs-person`, `excluded-list-worst` (trzy listy); `break-rule-excluded-is-red`. -- (a), verify (1).
- [x] `tools/fixtures/steps-declarations.json` -- nowa tabela `{ "cases": [ { "name", "script", "declared", "steps", "problem" } ] }`: co najmniej plain `$Steps = @('1','2')`; `[string[]]$Steps`; `$script:Steps`; `$global:Steps`; `$local:Steps`; `$STEPS` (wielkość liter); w `begin {}`; w `process {}`; tylko w funkcji (brak deklaracji); `$private:Steps` (brak deklaracji, jak dziś `Read-TopLevelList`); dwa przypisania (problem); `$Steps = Get-X` (problem); element bareword (problem); zła forma id (problem); duplikat (problem); `@()` (problem); brak przypisania. `declared`/`steps` jak `Read-TopLevelList` (`Declared`, `Items`), `problem` = `Problems.Count -gt 0`. -- jedna tabela dla dwóch czytników (b).
- [x] `tools/check-dpad-verdict.ps1` -- czytnik `$Steps` jako funkcja z regułą `Read-TopLevelList` (zwraca `Declared`, `Items`, `Problems`), bez `[scriptblock]::Create`; `extract` kończy się `exit 1`, gdy deklaracja nie jest dobra. Przypadki: `steps-table` (każdy wiersz tabeli, jeden przypadek z listą różnic w szczegółach), `steps-table-old-rule-is-red` (stara reguła na tabeli daje różnicę dla begin, process, `$script:Steps`, `[string[]]$Steps`), `map-exclusions: covered`, `map-exclusions: desktop`, `map-exclusions: gap` (ujemny: wpis), `map-item-exclusion` (wiersze `Get-MapItemExclusion`). `Get-MapItemExclusion` na liście funkcji z AST. Nagłówek. -- (b), verify (2).
- [x] `tools/test-coverage-map.ps1` -- w `Get-ItemProblems` reguła statusu dla `excluded` i `needsPerson` (tekst z I/O Matrix; tylko przy ważnym `status`); reguła numerowanego kroku dpad (tabela checków, które czytają `excluded` same: `check-netflix-dpad`). W `Invoke-SelfTest`: przypadki `excluded-on-covered`, `excluded-on-desktop-class`, `excluded-on-desktop-case`, `excluded-on-gap` (ujemny), `needs-person-on-covered`, `needs-person-on-desktop-class`, `needs-person-on-gap` (ujemny), `excluded-dpad-not-numbered`, `excluded-dpad-numbered` (ujemny); `steps-table` (`Read-TopLevelList` na każdym wierszu tabeli) i `steps-table-old-rule-is-red`. Nagłówek. -- (c), verify (1), (2).
- [x] `tools/coverage-map.schema.md` -- wiersze `excluded` i `needsPerson`: tylko pozycja `<check>#<krok>` ze statusem `live-only` albo `gap`; `excluded` wyklucza cały krok; `check-netflix-dpad` przyjmuje go tylko na numerowanym kroku; skrypt biegu: linia `FAIL` → `excluded` (powód `DW-<n>`), `PASS` zostaje `pass`, inne wyniki bez zmian, `fail` błędu checku albo mapy (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) zostaje `fail`; ranga w liście. Teksty nowych linii `FAIL`. Akapit `:147`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-453: Update z wynikiem (SHA, przypadki) i `status: closed`. DW-439: Update (wykluczenie całego kroku; pole podkroku albo prefiksu nie powstaje: mapa nie ma `excluded`, a pole to zmiana schematu i architektury), `status: open`.

**Acceptance Criteria:**
- Given gałąź ze zmianą, when `tools/live-run.ps1 -SelfTest` biegnie w `powershell` i w `pwsh`, then kod 0, `SELFTEST PASS`, przypadki `excluded-*` i `break-rule-excluded-is-red` `CASE PASS`, a `tools/live-run.ps1 -SelfTest -BreakRule excluded` daje kod 1 i `CASE FAIL excluded-fail-is-excluded`.
- Given gałąź ze zmianą, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w obu edycjach, then `SELFTEST PASS`, a przypadki `excluded-on-*`, `needs-person-on-*`, `excluded-dpad-*`, `steps-table*` `PASS`.
- Given gałąź ze zmianą, when `tools/check-dpad-verdict.ps1` biegnie w obu edycjach, then kod 0 i przypadki `steps-table`, `steps-table-old-rule-is-red`, `map-exclusions: covered`, `map-exclusions: desktop`, `map-exclusions: gap`, `map-item-exclusion`, `map-list` `CASE PASS`.
- Given jedna linia reguły czytnika zmieniona ręcznie (np. `Read-TopLevelList` bez `BeginBlock` albo czytnik `check-dpad-verdict` bez prefiksu `script:`), when biegnie test tego czytnika, then przypadek `steps-table` jest `FAIL` (wynik mutacji zapisany w Implementation Notes, zmiana cofnięta).
- Given `tools/test-coverage-map.ps1` na prawdziwej mapie (krok `coverage-map` bramki), when biegnie, then `MAP covered=33 live-only=252 gap=0` i `MAPTEST PASS` (5 pozycji `needsPerson` `live-only` przechodzi).
- Given `deferred-work.md`, when dev kończy, then DW-453 ma Update i `status: closed`, a DW-439 ma Update i `status: open`.
- Given wspólny `verify` epiki, when dev kończy, then `dotnet test --filter "Category!=Desktop"` zielone, `tools/check-checks-module.ps1 -NoDesktop` zielone w 5.1 i 7, jedna bramka `GATE PASS` z `MAP covered=33 live-only=252 gap=0`.

## Implementation Notes

Dev 6.7 (attempt 1), 2026-12-13, ALDER (B760 Pro RS/D4, Windows 11 Home); gałąź `worktree/frozen-owl`, baza `8cd48c0b` (`git merge-base --is-ancestor`: kod 0). Live checks off, verification stage off.

- **Recheck mapy na bazie** (`tools/coverage-map.json`, gałąź): `excluded` 0 pozycji; `needsPerson` 5 pozycji, wszystkie `live-only` kroki checków (`check-browserhost-cdp-reset#3`, `check-netflix-preflight#sound`, `check-home-s10#s10-edge`, `#s10-moonlight`, `#s10-desktop`); mapa bez zmian, `repo-copy` testu mapy przechodzi z nową regułą.
- `tools/check-netflix-dpad/verdict.ps1`: `Get-MapItemExclusion -Item` (czysta; `Dw`, `Problem`): brak pola → `''`; wartość nie `DW-[0-9]+` → `excluded must be DW-<n>`; `id` nie `check-...#krok` albo `status` poza `live-only`/`gap` → `excluded is allowed only for a live-only or gap item of a check step`. `Get-MapExclusions` woła ją po regule numerowanego kroku `$Steps`, więc kolejność problemów istniejących przypadków bez zmian. Strażnik pliku nazywa oba skrypty (`check-netflix-dpad.ps1` i `live-run.ps1`); `check-dpad-verdict.ps1` zna wyjątek tego jednego pliku (`$guardEndingOf`).
- `tools/live-run/plan.ps1`: ranga `fail` 4 > `could-not-run` 3 > `excluded` 2 > `not-applicable` 1 > `pass` 0. `ConvertTo-LiveRunExcluded`: tylko czysta linia `FAIL` (stan `line`, wynik `fail`, bez powodu) wywołania z `run` pozycji daje `excluded` z powodem `DW-<n>` i dowodem `<dowód> (excluded DW-<n>)`; `fail` z powodem (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) zostaje `fail`. Gałąź bez `run` bez mapowania. `-BreakRule excluded` wyłącza mapowanie. `Get-MapItemExclusion` jest wołana raz na pozycję.
- `tools/live-run.ps1`: dot-source `check-netflix-dpad\verdict.ps1` po `plan.ps1`; `ValidateSet` z `excluded`; pomoc; `New-FakeItem -Excluded`; 13 nowych przypadków (`excluded-fail-is-excluded`, `-missing-fail-is-fail`, `-pass-stays-pass`, `-other-results-stay`, `-check-errors-stay-fail`, `-on-covered-is-not-applied`, `-bad-dw-is-not-applied`, `-with-needs-person`, `-list-worst`, `-rank-above-not-applicable`, `-on-gap-is-applied`, `-without-run-is-not-applied`, `break-rule-excluded-is-red`). `-ShowPlan` na prawdziwej mapie: `PLAN invocations=32 run=31 skip=1 bad=0` (bez zmiany).
- `tools/test-coverage-map.ps1`: w `Get-ItemProblems` reguła statusu dla `excluded` i `needsPerson` (tylko przy ważnym `status`, tekst z I/O Matrix) i reguła numerowanego kroku dla `check-netflix-dpad` (tabela `$checksThatReadExcluded`, jak tabela osk z 6.5); nowy rodzaj przypadku `inline`; `Read-StepsTable`, `Get-StepsTableDifferences`, `Get-OldEndBlockStepsDeclared`; 12 nowych przypadków (`excluded-on-covered`, `-on-desktop-class`, `-on-desktop-case`, `-on-gap`, `needs-person-on-covered`, `-on-desktop-class`, `-on-gap`, `excluded-dpad-not-numbered`, `-dpad-numbered`, `-other-check-not-numbered`, `steps-table`, `steps-table-old-rule-is-red`). Liczba przypadków 176 (przed zmianą 164; `MinimumCases` 142 bez zmiany).
- `tools/check-dpad-verdict.ps1`: `Read-StepsDeclaration` (reguła `Read-TopLevelList`, bez `[scriptblock]::Create`; Set-Variable zostaje, bo strażnik testu mapy zabrania przypisania `$Steps`); `extract` kończy się `exit 1` bez dobrej deklaracji; przypadki `steps-table`, `steps-table-old-rule-is-red`, `map-exclusions: covered`, `map-exclusions: desktop`, `map-exclusions: gap`, `map-item-exclusion` (14 wierszy); `Get-MapItemExclusion` na liście funkcji z AST.
- `tools/fixtures/steps-declarations.json`: 34 wiersze (`declared`, `steps`, `problem`); stara reguła (tylko EndBlock i dokładny tekst `$Steps`) różni się od tabeli w `begin-block`, `process-block`, `script-scope`, `global-scope`, `local-scope`, `typed`, `upper-case` (sprawdza `steps-table-old-rule-is-red` w obu skryptach).
- `tools/coverage-map.schema.md`: wiersze `excluded` i `needsPerson`, ranga listy `run`, akapit o czytnikach `$Steps`.
- **Mutacje** (jedna linia, ręcznie, cofnięte; stan pliku po każdej sprawdzony `git diff --stat`): (1) `Read-TopLevelList` bez `BeginBlock` (`@($Ast.ProcessBlock, $Ast.EndBlock)`): `tools/test-coverage-map.ps1 -SelfTest` kod 1, `FAIL steps-table` (wiersze `begin-block` i `two-assignments-in-two-blocks`); (2) `Read-StepsDeclaration` bez prefiksu `script:` w wzorcu nazwy: `tools/check-dpad-verdict.ps1` kod 1, `CASE FAIL steps-table`. (3) `-BreakRule excluded`: kod 1, `CASE FAIL excluded-fail-is-excluded`.
- **Przegląd** (thorough, 4 soczewki): 24 uwagi, 0 `high`/`medium`; poprawki: wiersze tabeli (kształty rzeczywiste), porównanie liczby elementów, 7 wierszy dowodu starej reguły, przypadki `excluded-on-gap-is-applied` i `excluded-without-run-is-not-applied`, `[0-9]` w `Get-MapItemExclusion`, komunikat `extract`, zdanie w schemacie o wykluczeniu na wszystkie wywołania `run`. Odroczone: brak.
- Decyzje (auto): bez nowych poza planem (Design Notes). `needsPerson` w skrypcie biegu bez zmian (wygrywa z `excluded`).

## Plan Change Log

## Review Triage Log

### 2026-12-13 — Review pass
- verdicts: 24 findings — high 0, medium 0, low 21, false 3, maybe-false 0 (Blind Hunter 12, Edge Case Hunter 8, Verification Gap 0, Intent Alignment 4 divergences; the intent audit is descriptive, its four divergences are graded here)
- findings:
  - `[low]` `[reject]` Blind 1: reguła `excluded` w trzech miejscach (`Get-MapItemExclusion`, kopia w teście mapy, tabela dpad) może się rozjechać — kopia w teście mapy jest decyzją planu (test mapy niczego nie importuje, jak tabela osk z 6.5), a poprawka (test porównujący trzy kopie) to nowa zależność między plikami; przypadki `excluded-*` testu mapy i `map-item-exclusion` pilnują tych samych wierszy.
  - `[low]` `[reject]` Blind 2: skrypt biegu zależy od pliku `verdict.ps1` jednego checku — decyzja (auto) planu w Design Notes (odrzucone: funkcja w module i dot-source `plan.ps1` z `verdict.ps1`); strażnik pliku i test `split-files` mówią o obu skryptach.
  - `[low]` `[patch]` Blind 3 (ta sama przyczyna: Edge 2): dwie kopie `Get-StepsTableDifferences` sprawdzają różne rzeczy — kopia testu mapy sprawdza kształt tabeli, a kopia `check-dpad-verdict` nie; skutek jest realny tylko dla źle zbudowanej tabeli (zgłasza ją test mapy w bramce). Poprawka: obie kopie porównują też liczbę elementów `steps` (zob. Edge 3). Pełny kształt tabeli zostaje w teście mapy.
  - `[low]` `[reject]` Blind 4 (ta sama przyczyna: Edge 4): `Read-StepsDeclaration` bierze przypisanie złożone (`$Steps += ...`) jako deklarację — to ta sama reguła co `Read-TopLevelList` (każdy operator przypisania), a ticket każe mieć jedną regułę, nie ją zmieniać; strażnik testu mapy zgłasza inne przypisania `Steps` poza deklaracją.
  - `[low]` `[patch]` Blind 5: tabela nie ma kształtów rzeczywistych (lista w wielu liniach, `;`, komentarz, `$Steps = '1','2'`, rzutowanie po prawej, lista zagnieżdżona) — dopisane wiersze `multi-line`, `semicolon-statements`, `trailing-comment`, `list-without-array-operator`, `cast-on-the-right`, `nested-array` (wynik obu czytników sprawdzony przebiegiem).
  - `[low]` `[patch]` Blind 6: dowód „stara reguła czerwona” sprawdzał 4 z 7 wierszy z komentarza tabeli — oba skrypty sprawdzają teraz 7 (`begin-block`, `process-block`, `script-scope`, `global-scope`, `local-scope`, `typed`, `upper-case`).
  - `[low]` `[reject]` Blind 7: `map-exclusions: desktop` sprawdza filtr id, nie regułę — regułę dla `desktop:` mają wiersze `map-item-exclusion` i przypadki `excluded-on-desktop-*` testu mapy; przypadek z planu zostaje jako dowód, że `Get-MapExclusions` takiej pozycji nie czyta.
  - `[low]` `[patch]` Blind 8: `excluded` to nowy wynik, a żaden odbiorca (raport, linia `LIVE-RUN`, podsumowanie) go nie zna, i brak przypadku `gap` z `excluded` w skrypcie biegu — odbiorcy to wpis 8 epiki (Boundaries planu: „Bez pracy wpisów 8, 11-17”), a ranga i zdanie dla Winstona są w Design Notes i w Open handoffu; dopisany przypadek `excluded-on-gap-is-applied`.
  - `[low]` `[patch]` Blind 9: wykluczenie jest na krok we wszystkich wywołaniach `run`, więc nowy błąd tego samego kroku jest ukryty do zamknięcia wpisu — własność z DW-439 i z `excluded-list-worst`; poprawka to zdanie w schemacie (dopisane w wierszu `excluded`).
  - `[false]` `[reject]` Blind 10: nowa reguła `needsPerson` może zaczerwienić prawdziwą mapę — `repo-copy` testu mapy (prawdziwa mapa) i pięć pozycji `needsPerson` (wszystkie `live-only` kroki checków) przechodzą; `$Matches[1]` i `[2]` to grupy `$checkItemPattern` zdefiniowanego obok.
  - `[low]` `[reject]` Blind 11: tekst linii w schemacie różny od kodu i długie komórki — tekst schematu to `<check>` podstawiony nazwą checku (dla dpad zgodny); styl komórek tabeli schematu zostaje jak przy istniejących wierszach.
  - `[low]` `[reject]` Blind 12: brak przypadku `excluded` nie-napis w skrypcie biegu — ta sama funkcja `Get-MapItemExclusion` ma wiersze `94` i `null` w `map-item-exclusion`; `New-FakeItem` nie buduje `null`.
  - `[low]` `[reject]` Edge 1: źle zbudowana tabela w `check-dpad-verdict` (brak pola, zły typ) — tabela jest danymi repozytorium i jej kształt sprawdza `steps-table` testu mapy w bramce; błąd głośny, nie cichy.
  - `[low]` `[patch]` Edge 2: kopie `Get-StepsTableDifferences` sprawdzają różne rzeczy — ta sama przyczyna i ta sama poprawka co Blind 3 (liczba elementów `steps` w obu kopiach).
  - `[low]` `[reject]` Edge 4: złożone przypisanie `$Steps +=` jako deklaracja — ta sama przyczyna i ta sama odmowa co Blind 4.
  - `[low]` `[patch]` Edge 3: wiersz `empty-id` (`steps: [""]`) i wynik `[]` dają ten sam tekst po `-join` — oba skrypty porównują teraz też liczbę elementów.
  - `[low]` `[patch]` Edge 5: komunikat `extract` bez deklaracji kończył się pustym powodem — dopisany tekst „no assignment of $Steps in the begin, process or end block”.
  - `[low]` `[patch]` Edge 6: `\d` w `Get-MapItemExclusion` przyjmuje cyfry spoza ASCII, a test mapy `[0-9]` — zmienione na `[0-9]` (reguła pozycji; `Get-MapExclusions` nie zmieniona w części numerowanego kroku, istniejący `\d`).
  - `[low]` `[patch]` Edge 7: brak przypadku pozycji z `excluded` bez `run` — dopisany `excluded-without-run-is-not-applied`.
  - `[false]` `[reject]` Edge 8: w diffie nie ma `deferred-work.md` — diff wyklucza `_bmad-output` (wpisy DW to zadanie planu, robione po przeglądzie; zob. Auto Run Result).
  - `[false]` `[reject]` Intent 3 (d, b): `deferred-work.md` poza diffem — jak Edge 8.
  - `[low]` `[reject]` Intent 3 (b): kopia reguły w teście mapy nie jest porównywana z funkcją wspólną — jak Blind 1.
  - `[low]` `[reject]` Intent 3 (b): czytniki `$Steps` są porównywane z tabelą, nie ze sobą — tak ma działać „jedna tabela przypadków” (jak 4.21); każdy wiersz ma wynik oczekiwany, więc rozjazd jest czerwony w wierszu, który go widzi (zob. Blind 5).
  - `[low]` `[reject]` Intent 3 (c): reguła „tylko numerowany krok” dla `check-netflix-dpad` wykracza poza zdanie (c) — decyzja (auto) planu w Design Notes („Różnica numerowany krok”: ta sama reguła co `Get-MapExclusions`).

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

Maszyna: ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`, Windows 11 Home). Każde polecenie raz po ostatniej zmianie kodu (commit `577df7af48a8d7d016263e3c4310b25cd65cdcfa`; pierwszy przebieg tych samych poleceń na `f58ecb35aba1f6165b7f0fdc46efc54d7618d9fc` poprzedził poprawki przeglądu i nie jest tu liczony). Logi pełnych biegów testów: `%TEMP%\mediastation-briefs\6.7-dev-test-1.log` (na `f58ecb35`), `6.7-dev-test-2.log` (na `577df7af`); żaden test nie był czerwony. Log konsoli bramki: `%TEMP%\mediastation-briefs\6.7-gate-console.log`, folder `%TEMP%\mediastation-briefs\6.7-gate`.

**Commands** (kod wyjścia, wynik; wszystkie na `577df7af`):
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 64 cases`, `break-rule-excluded-is-red` `CASE PASS`; `powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest` -- kod 0, `SELFTEST PASS: 64 cases`.
- `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest -BreakRule excluded` -- kod 1, `CASE FAIL excluded-fail-is-excluded` (też `excluded-list-worst`, `excluded-rank-above-not-applicable`, `excluded-on-gap-is-applied`).
- `pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan` -- kod 0, `PLAN invocations=32 run=31 skip=1 bad=0`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i to samo w `powershell` -- kod 0 i 0, `SELFTEST PASS: 176 cases` w obu.
- `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` i to samo w `powershell` -- kod 0 i 0, 0 `CASE FAIL`, `All verdict cases passed.`
- Mutacje (jedna linia, ręcznie, cofnięta, drzewo czyste po każdej): `Read-TopLevelList` bez `BeginBlock` -- `tools/test-coverage-map.ps1 -SelfTest` kod 1, `FAIL steps-table` (wiersze `begin-block`, `two-assignments-in-two-blocks`); `Read-StepsDeclaration` bez prefiksu `script:` -- `tools/check-dpad-verdict.ps1` kod 1, `CASE FAIL steps-table`; `Read-StepsDeclaration` bez `ProcessBlock` -- kod 1, `CASE FAIL steps-table`.
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop` i to samo w `powershell` -- kod 0 i 0, `All module cases passed.`, 0 `CASE FAIL`.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- kod 0, `total 6439, failed 0, succeeded 6439, skipped 0` (log `6.7-dev-test-2.log`).
- `tools/run-gates.ps1 -Ref 6.7` (w tle, limit 60 min) -- kod 0, ostatnia linia `GATE PASS`; `DOTNET passed=6439 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3812 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0`, `RUNNER vitest-edge passed=112 failed=0`, `RUNNER node passed=131 failed=0`, `RUNNER selftest passed=5334 failed=0`, `RUNNER check passed=1574 failed=0 skipped=16`; `MAP covered=33 live-only=252 gap=0`.
- `git diff --stat` po edycjach -- tylko własne linie (pliki `tools/*.ps1` CRLF, sprawdzone `6.7-crlf.ps1`: bez gołego LF).

**Live (not-applicable: live checks off):**
- Prawdziwy bieg `tools/live-run.ps1` z pozycją `excluded` na prawdziwym checku -- not-applicable, reason `live checks off` i `verification stage off` (skrypt bez przełączników i tak kończy się kodem 2 do wpisu 17).
- `tools/check-netflix-dpad.ps1` z mapą z `excluded` (start czyta mapę) -- not-applicable, reason `live checks off` i `verification stage off`.

## Auto Run Result

Dev 6.7 (bmad-build-auto, trasa `full`, attempt 1), 2026-12-13, ALDER (B760 Pro RS/D4, Windows 11 Home), baza `8cd48c0b3f518341e0987dfb36604ea6ff9a7707`. Live checks off, verification stage off. Status: `built`.

**Zmiana.** Pole `excluded` mapy daje w skrypcie biegu wynik `excluded` (powód `DW-<n>`), gdy linia `STEP <krok> FAIL` jest czysta; `PASS` zostaje `pass`, inne wyniki bez zmian, `fail` z powodem (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) zostaje `fail`; ranga `fail > could-not-run > excluded > not-applicable > pass`. Jedna reguła pola (`Get-MapItemExclusion`) dla `check-netflix-dpad` i skryptu biegu; `excluded` i `needsPerson` tylko przy `live-only` i `gap` pozycji `<check>#<krok>` (schemat i test mapy), `excluded` w `check-netflix-dpad` tylko na numerowanym kroku; jedna reguła czytnika `$Steps` i jedna tabela przypadków (`tools/fixtures/steps-declarations.json`, 34 wiersze) dla `Read-TopLevelList` i `Read-StepsDeclaration`.

**Pliki.**
- `tools/check-netflix-dpad/verdict.ps1` — `Get-MapItemExclusion`; `Get-MapExclusions` ją woła; strażnik pliku.
- `tools/live-run/plan.ps1` — ranga, `ConvertTo-LiveRunExcluded`, mapowanie w `Get-LiveRunItemResults`.
- `tools/live-run.ps1` — dot-source `verdict.ps1`, `-BreakRule excluded`, pomoc, 13 przypadków.
- `tools/check-dpad-verdict.ps1` — `Read-StepsDeclaration`, przypadki `steps-table`, `steps-table-old-rule-is-red`, `map-exclusions: covered|desktop|gap`, `map-item-exclusion`; strażnik pliku `verdict.ps1`.
- `tools/test-coverage-map.ps1` — reguła statusu i numerowanego kroku dpad, przypadki `excluded-*`, `needs-person-on-*`, `steps-table*`.
- `tools/coverage-map.schema.md` — wiersze `excluded`, `needsPerson`, `run`; akapit o czytnikach `$Steps`.
- `tools/fixtures/steps-declarations.json` — tabela przypadków (nowy plik).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-453 `closed` z Update; DW-439 `open` z Update (wykluczenie całego kroku, brak pola podkroku i prefiksu).
- Commity: `f58ecb35aba1f6165b7f0fdc46efc54d7618d9fc` (zmiana), `577df7af48a8d7d016263e3c4310b25cd65cdcfa` (poprawki przeglądu i log triage); commit końcowy z planem i DW: SHA w handoffie.

**Przegląd (thorough, 4 soczewki).** 24 uwagi: high 0, medium 0, low 21, false 3. Poprawki (patch): kształty rzeczywiste i liczba elementów w tabeli, 7 wierszy dowodu „stara reguła czerwona”, przypadki `excluded-on-gap-is-applied` i `excluded-without-run-is-not-applied`, `[0-9]` w `Get-MapItemExclusion`, komunikat `extract`, zdanie w schemacie o wykluczeniu we wszystkich wywołaniach `run`. Odrzucone z powodem: zob. `## Review Triage Log` (kopia reguły w teście mapy i zależność skryptu biegu od `verdict.ps1` to decyzje planu; przypisanie złożone `$Steps +=` ma tę samą regułę co `Read-TopLevelList`; odbiorcy wyniku `excluded` to wpis 8). Odroczone: brak (`deferred: []`, bez nowych wpisów DW).

**Follow-up review recommended:** `false` (patch: high 0, medium 0, low 8).

**Weryfikacja:** zob. `## Verification` (komendy z kodem wyjścia i SHA, `GATE PASS`, mutacje czytników).

**Ryzyka resztkowe.** Żywy bieg z prawdziwym `excluded` nie był uruchomiony (live checks off); prawdziwa mapa nie ma żadnego `excluded`, więc reguła jest sprawdzona na fałszywych mapach i liniach. Kopia reguły statusu w teście mapy i `Get-MapItemExclusion` to dwie implementacje, pilnowane tymi samymi wierszami przypadków, nie wspólnym kodem. Zdanie o `excluded` i `needsPerson` tylko przy `live-only` i `gap` AD-22 nie mówi wprost: prośba do Winstona w Open handoffu.