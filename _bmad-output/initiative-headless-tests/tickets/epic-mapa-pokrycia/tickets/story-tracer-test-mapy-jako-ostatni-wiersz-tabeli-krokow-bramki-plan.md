---
title: 'Tracer: test mapy jako ostatni wiersz tabeli kroków bramki'
type: feature
ticket: 3
created: '2026-12-03'
status: ready-for-dev
baseline_revision: '6bafb245ec0c5aab0bdf257e59f90c626ab48295'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/coverage-map.schema.md'
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** `tools/coverage-map.json` i linie `STEP` istnieją (3.2), ale nic ich nie sprawdza: bramka ma w miejscu testu mapy pustą funkcję `Invoke-MapStep`, a raport nie ma linii `MAP` (AD-20, AD-22). Pozycja mapy bez kroku albo krok bez pozycji nie daje dziś czerwieni.

**Approach:** Druga połowa tracera. Nowy skrypt `tools/test-coverage-map.ps1` sprawdza schemat mapy i bijekcję kroków z literału `$Steps` (AST) z pozycjami `<check>#<krok>`, drukuje `MAP covered=<n> live-only=<n> gap=<n>` i ma `-SelfTest` na kopii mapy i na fałszywych checkach w folderze tymczasowym. `tools/run-gates.ps1` dostaje ostatni wiersz tabeli kroków `coverage-map`, przepisuje linię `MAP` przed `GATE`, a `Invoke-MapStep` znika. Pozycja `check-release-package#6` przechodzi na `live-only` (decyzja przeniesiona z 3.2).

## Boundaries & Constraints

**Always:**
- Kod, komentarze i wyjście skryptów po angielsku, ASD-STE100. Oba skrypty: tylko ASCII, działają w Windows PowerShell 5.1 i w pwsh 7.
- Test mapy czyta mapę i pliki checków; nie uruchamia checków, aplikacji, Edge, `dotnet` ani `npm`. Nie importuje modułu `MediaStation.Checks.psm1`. Żadna jego funkcja nie ma nazwy z `$moved` w `tools/check-checks-module.ps1` (linia 143) ani `Get-RunEntries`.
- Test mapy sprawdza każdą regułę `tools/coverage-map.schema.md` poza trzema „not checked yet”: inwentarz (3.5), bijekcja pozycji `desktop:` (3.20, 3.21), wywołanie `Write-StepResult` na każdy krok i check bez `$Steps` (3.22). Pozycja `desktop:` dostaje dziś tylko sprawdzenie schematu.
- Wyjście testu mapy: jedna linia `FAIL <where>: <problem>` na problem (`<where>` = `id` pozycji, nazwa checku bez `.ps1` albo `map`), potem `MAP covered=<n> live-only=<n> gap=<n>` (gdy mapa się parsuje i `items` to tablica; liczy pozycje po `status`), na końcu `MAPTEST PASS` albo `MAPTEST FAIL: <n> problems`. Kod wyjścia 0 tylko bez problemów, inaczej 1. `gap` większe od 0 przy pozycjach poprawnych to PASS.
- Wiersz `coverage-map` ma to samo co inne kroki: limit `-StepTimeoutMinutes`, log `<LogDir>\coverage-map.log`, linię `PASS|FAIL coverage-map <s> s`, udział w `GATE` i zaślepkę self-testu. Biegnie jako ostatni krok, po 14 krokach czystych checków.
- Kolejność raportu: `DOTNET ...`, `CHECKS ...`, `MAP covered=<n> live-only=<n> gap=<n>` (z logu kroku; `n/a` dla trzech pól, gdy log nie ma linii), `GATE PASS|FAIL`.
- Nowy wpis w `deferred-work.md` nie dostaje numeru: nagłówek i każde cytowanie to `DW-NEW-3.3-<k>` (k od 1).

**Never:**
- Bez zmian w `tools/check-release-package.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1`, `tools/run-all-check-selftests.ps1`, `.github/workflows/*.yml`, `_bmad/custom/*`, `AGENTS.md`, architekturze.
- Bez zmian mapy poza pozycją `check-release-package#6`. Bez inwentarza, bez `Write-CaseResult`, bez strażnika `Write-StepResult` i trybu ścisłego (3.4, 3.5, 3.22). Bez kroku `npm-test-edge`; `Invoke-EdgeStep` zostaje bez zmian.
- Nazwa testu mapy bez prefiksu `check-`: plik `check-*.ps1` wszedłby do `CheckInventoryTests`, do `run-all-check-selftests.ps1` i do wzoru zakazanego w `RunGatesScriptTests`.
- Bez żywego checku i bez Edge: live checks off.

## I/O & Edge-Case Matrix

Przypadki `tools/test-coverage-map.ps1 -SelfTest` (każdy w folderze tymczasowym, nigdy na pliku repo). „Kopia” = kopia mapy repo ze zmianą, z prawdziwym folderem `tools`. „Fikstura” = folder z fałszywymi plikami `check-*.ps1` (tylko parsowane) i mapą do nich. „FAIL x” = wyjście ma linię `FAIL x: `, kod 1.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `repo-copy` | kopia bez zmian | kod 0, linia `MAP covered=`, `MAPTEST PASS`, brak `FAIL ` | Brak |
| `step-item-removed` | kopia bez `check-release-package#3` | FAIL `check-release-package#3` | Brak |
| `item-without-step` | kopia + `check-release-package#7` (`covered`, poprawne `tests`) | FAIL `check-release-package#7` | Brak |
| `gap-without-owner` | kopia, `#1` to `gap` z `reason` i `run`, bez `owner` | FAIL `check-release-package#1` | Brak |
| `live-only-without-reason` | kopia, `#4` bez `reason` | FAIL `check-release-package#4` | Brak |
| `excluded-without-dw` / `excluded-with-dw` | kopia, `#4` z `"excluded": "418"` / z `"DW-418"` | FAIL `check-release-package#4` / kod 0 | Brak |
| `no-status`, `bad-status` | kopia, `#2` bez `status` / ze `"done"` | FAIL `check-release-package#2` | Brak |
| `duplicate-id` | kopia, druga pozycja `#2` | FAIL `check-release-package#2` | Brak |
| `covered-without-tests`, `bad-runner`, `tests-on-live-only` | kopia: `#2` z `tests: []`; `#2` z `foo:x`; `#4` z `tests` | FAIL id pozycji | Brak |
| `unknown-field`, `owner-on-covered`, `needs-person-not-true` | kopia: `#2` z polem `note`; `#2` z `owner`; `#4` z `needsPerson: false` | FAIL id pozycji | Brak |
| `live-only-without-run`, `run-of-another-check` | kopia: `#4` bez `run`; `#4` z `run` `tools/check-log-append.ps1` | FAIL `check-release-package#4` | Brak |
| `not-json`, `wrong-schema-version` | plik mapy to nie JSON; `schemaVersion: 2` | FAIL `map`; przy `not-json` brak linii `MAP ` | Brak |
| `counts` | fikstura: check `check-fake` z `$Steps = @('1','2','3')`, mapa: `#1` `covered`, `#2` `live-only`, `#3` `gap` z `owner` `epic-luki-mapy` | kod 0, `MAP covered=1 live-only=1 gap=1` | Brak |
| `check-without-steps-needs-no-item` | fikstura + check bez `$Steps`, bez pozycji | kod 0 | Brak |
| `item-of-check-without-steps`, `item-of-missing-check` | fikstura + pozycja `check-nosteps#1`; pozycja `check-absent#1` | FAIL id pozycji | Brak |
| `steps-not-literal`, `steps-twice`, `steps-duplicate`, `steps-bad-id` | fikstura: `$Steps = @('1', $x)`; dwa przypisania `$Steps`; `@('1','1')`; `@('1 a')` | FAIL nazwa checku | Brak |
| `check-parse-error` | fikstura: check z błędem składni | FAIL nazwa checku | Brak |
| `desktop-item-schema-only` | kopia + `desktop:Fake.Class` `live-only` z `reason` i `run` | kod 0 | Brak |

Przypadki `tools/run-gates.ps1 -SelfTest` (nowe; razem 32): `all-pass` dostaje `PASS coverage-map ` i `MAP covered=1 live-only=2 gap=0` w kolejności `PASS check-log-append [7] ` → `PASS coverage-map ` → `CHECKS runs=` → `MAP covered=` → `GATE PASS`; `map-fail` (zaślepka: kod 1, linia `MAP covered=1 live-only=2 gap=1`) → `FAIL coverage-map `, `MAP covered=1 live-only=2 gap=1` przed `GATE FAIL`; `no-map-line` (zaślepka: kod 0, bez linii) → `FAIL coverage-map `, `no line "MAP covered=<n> live-only=<n> gap=<n>" in the log`, `MAP covered=n/a live-only=n/a gap=n/a`, `GATE FAIL`.

</intent-contract>

## Code Map

- `tools/run-gates.ps1` -- skrypt bramki (826 linii). `$stepTable` (115–123): 7 wierszy `Name`/`Tool`/`Dir`/`Args`; `Tool = 'shell'` to host skryptu (`Get-ShellPath`), `{tools}` zamienia `Get-GateSteps`. `Get-GateSteps` (337–381) dodaje 14 kroków czystych checków po całej tabeli: musi wstawić je zaraz po wierszu `selftests`, żeby `coverage-map` (ostatni wiersz tabeli) biegł ostatni. `Get-StubScript` (257–325): zaślepka na krok i przypadek; dodać gałąź `coverage-map`. `Invoke-GateStep` (413–471): wzór czytania linii z logu kroku to gałąź `$noDesktopCheck` z `Get-NoDesktopCount` (242–248); dodać gałąź `coverage-map` i pole `Map` w obu obiektach wyniku (422, 470). `Invoke-MapStep` (477–479) i jego wywołanie (801) usunąć; `Invoke-EdgeStep` (473–475, 800) zostaje. Raport (809–817): linia `MAP` po `CHECKS`, przed `GATE`. `Invoke-SelfTest` (633–765): tablica `$cases`, sprawdzenie `Has`/`Not` (735–736); dodać właściwość `Order` i jej sprawdzenie. Nagłówek (1–90): krok 9 i linia `MAP` w opisie; zdania „levels L0-L2” w `.SYNOPSIS` nie ruszać (ticket 3.27).
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` (12) dostaje `coverage-map` na końcu; `The_steps_are_the_seven_...` (29) i `The_edge_and_map_steps_...` (39) do zmiany; `StepLines()` (209) czyta tylko linie z `Tool = '` i `Name = '`. Test „no live check” (82–95) zabrania w skrypcie wzoru `check-[A-Za-z0-9-]+\.ps1`.
- `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 30` (15) → 32; wzór uruchomienia `pwsh -File ... -SelfTest` z limitem i opisem porażki (`Describe`), do skopiowania w nową klasę.
- `tools/coverage-map.json` -- 6 pozycji `check-release-package#1..6`; `#6` (50–56) przechodzi na `live-only`.
- `tools/coverage-map.schema.md` -- zdanie o teście mapy (linia 3) i znaczniki „not checked yet”.
- `tools/check-release-package.ps1:65` -- jedyny dziś literał `$Steps = @('1', '2', '3', '4', '5', '6')`, na górnym poziomie skryptu; inne użycia `$Steps` w pliku to odczyty. Tylko do czytania.
- `tests/MediaStation.Core.Tests/CheckInventoryTests.cs`, `tools/run-all-check-selftests.ps1` -- wybierają pliki `tools/check-*.ps1`; nowy skrypt bez prefiksu `check-` ich nie dotyczy.
- `tools/check-checks-module.ps1` -- reguły dla każdego `tools/*.ps1`: parsuje się w obu edycjach, nie definiuje nazw z `$moved`, każda funkcja `Stop-*` ma `exit` albo `throw`. Tylko do czytania.
- `tools/check-release-package.ps1` (`Invoke-SelfTest`, przechwycenie `6>&1`) -- wzór self-testu w procesie: logika w funkcji, przypadki z `Assert-Case`, linia `SELFTEST PASS: <n> cases`.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/test-coverage-map.ps1` -- nowy skrypt: parametry `-MapPath` (domyślnie `<PSScriptRoot>\coverage-map.json`), `-ToolsDir` (domyślnie `$PSScriptRoot`), `-SelfTest`; funkcja `Invoke-CoverageMapTest -MapPath -ToolsDir` (pisze linie przez `Write-Host`, zwraca 0/1), górny poziom `exit`; reguły według Design Notes; `Invoke-SelfTest` z przypadkami macierzy (nazwy jak w macierzy, linie `PASS <case>`/`FAIL <case>`, `SELFTEST PASS: <n> cases` albo `SELFTEST FAIL: <k> of <n> cases`, kod 0/1), folder tymczasowy usuwany w `finally`; nagłówek `.SYNOPSIS`/`.DESCRIPTION`/`.EXAMPLE` -- test mapy (AD-22), verify (1), (2).
- [ ] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- nowa klasa: `[Theory]` z `pwsh` i `powershell` uruchamia `tools/test-coverage-map.ps1 -SelfTest` (wzór `RunGatesSelfTestTests`, limit 5 min) i wymaga kodu 0 i `SELFTEST PASS: <n> cases` z `n` co najmniej 30 (stała `MinimumCases`); `[Fact]`: plik jest tylko ASCII -- przypadki ujemne biegną w każdej bramce (krok `dotnet-test`), bez cechy `Desktop`.
- [ ] `tools/run-gates.ps1` -- wiersz `[pscustomobject]@{ Name = 'coverage-map'; Tool = 'shell'; Dir = 'repo'; Args = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\test-coverage-map.ps1"' }` jako ostatni w `$stepTable`; `Get-GateSteps` wstawia kroki czystych checków po wierszu `selftests`; `Invoke-GateStep` czyta ostatnią linię `^MAP covered=(\d+) live-only=(\d+) gap=(\d+)[ \t\r]*$` z logu (brak: FAIL z powodem `no line "MAP covered=<n> live-only=<n> gap=<n>" in the log`); raport `Write-Host ('MAP covered={0} live-only={1} gap={2}' -f ...)` po `CHECKS`; usunąć `Invoke-MapStep`; zaślepka `coverage-map` i przypadki `map-fail`, `no-map-line`, `Order` w `all-pass`; nagłówek -- AD-20, verify (3).
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` z `coverage-map` na końcu (test „eight”); test Edge bez mapy plus asercja: brak `Invoke-MapStep` w skrypcie; nowy test: wiersz `coverage-map` ma `Tool = 'shell'` i `{tools}\test-coverage-map.ps1`, a literał `'MAP covered={0} live-only={1} gap={2}'` stoi po literale `CHECKS` i przed `Write-Host 'GATE PASS'` -- verify (3).
- [ ] `tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs` -- `MinimumCases = 32` i komentarz (ticket 3.3: 30 przed).
- [ ] `tools/coverage-map.json` -- `#6`: `status` `live-only`, bez `tests`, `reason` według Design Notes, `run` `tools/check-release-package.ps1 -Version 0.0.0-test.1` -- przeniesiona decyzja 3.2.
- [ ] `tools/coverage-map.schema.md` -- linia 3: test mapy to `tools/test-coverage-map.ps1`, ostatni krok bramki `coverage-map`; „not checked yet” przy: bijekcji `desktop:` (3.20, 3.21), wywołaniu `Write-StepResult` na krok i checku bez `$Steps` (3.22), inwentarzu (3.5); forma `owner` i reguła `run` z Design Notes.

**Acceptance Criteria:**
- Given gałąź z tą zmianą, when `tools/test-coverage-map.ps1` biegnie na mapie repo w pwsh i w 5.1, then każdy bieg ma kod 0, linię `MAP covered=2 live-only=4 gap=0` i ostatnią linię `MAPTEST PASS`.
- Given gałąź z tą zmianą, when `tools/test-coverage-map.ps1 -SelfTest` biegnie w pwsh i w 5.1, then każdy bieg ma kod 0, `SELFTEST PASS: 30 cases` (30 nazw przypadków z macierzy) i linię `PASS <case>` dla każdej nazwy, a `git status --short` po biegu nie pokazuje zmiany `tools/coverage-map.json`.
- Given gałąź z tą zmianą, when `tools/run-gates.ps1 -SelfTest` biegnie w pwsh i w 5.1, then każdy bieg ma kod 0, `SELFTEST PASS (32 cases)` i linie `PASS selftest all-pass`, `PASS selftest map-fail`, `PASS selftest no-map-line`.
- Given gałąź z tą zmianą, when pełna bramka biegnie, then ostatnia linia to `GATE PASS`, a wyjście ma `PASS coverage-map <s> s` po ostatnim kroku czystego checku i `MAP covered=2 live-only=4 gap=0` między `CHECKS` i `GATE PASS`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Reguły testu mapy** (problem = linia `FAIL <where>: ...`):
- plik: czyta `[IO.File]::ReadAllText` i `ConvertFrom-Json`; błąd parsowania, `schemaVersion` różne od `1`, brak tablicy `items`, pole najwyższego poziomu inne niż te dwa → `FAIL map`.
- pozycja: tylko pola `id`, `status`, `tests`, `reason`, `owner`, `excluded`, `needsPerson`, `run`; `id` niepusty string, unikalny, forma `^check-[a-z0-9-]+#[0-9A-Za-z][0-9A-Za-z-]*$` albo `^desktop:\S+$`; `status` w `covered|live-only|gap`; `tests` tylko przy `covered`, niepusta tablica stringów `^(dotnet|vitest|vitest-edge|node|selftest|check):.+$`; `reason` niepusty (po `Trim`) przy `live-only` i `gap`; `owner` tylko przy `gap`, wymagany, `^(epic-[a-z0-9][a-z0-9-]*|[0-9]+\.[0-9]+|backlog-[0-9]+)$`; `excluded` `^DW-[0-9]+$`; `needsPerson` tylko `$true` (typ bool); `run` niepusty przy `live-only` i `gap`, a przy pozycji `<check>#<krok>` zaczyna się od `tools/<check>.ps1` i dalej jest koniec albo spacja.
- AST: każdy `<ToolsDir>\check-*.ps1` (bez podfolderów) przez `[System.Management.Automation.Language.Parser]::ParseFile`. Błąd parsowania → `FAIL <check>`. Przypisania `$Steps` (`AssignmentStatementAst`, lewa strona zmienna `Steps`, bez rozróżnienia wielkości liter, w całym pliku): zero → check bez deklaracji (dziś nie sprawdzany, 3.22); jedno → musi stać wśród instrukcji najwyższego poziomu, prawa strona to `@(...)` z samymi `StringConstantExpressionAst`, niepusta, bez powtórzeń (porządkowo), każdy element `^[0-9A-Za-z][0-9A-Za-z-]*$`; więcej niż jedno → `FAIL <check>`.
- bijekcja: krok zadeklarowany bez pozycji `<check>#<krok>` → `FAIL <check>#<krok>: the step has no item in the map`; pozycja `<check>#<krok>`, której checku nie ma, który nie ma deklaracji albo której kroku nie ma w deklaracji → `FAIL <id>: the item has no step in a $Steps declaration`. Porównanie porządkowe (wielkość liter).

**Fikstury JSON w self-teście:** przypadki „kopia” zmieniają obiekt z `ConvertFrom-Json` i zapisują `ConvertTo-Json -Depth 6`; w 5.1 tablica jednego elementu musi zostać tablicą (`@(...)` przy przypisaniu, sprawdzić w obu edycjach). Przypadki fikstury i `not-json` piszą tekst JSON wprost. Pliki fałszywych checków to tekst, który test tylko parsuje.

**Pozycja `#6`** (2026-12-03 (auto), Plan 3.3, ran on ALDER): `live-only`, bo krok 6 czyta log użytkownika po biegu opublikowanego `MediaStation.exe --version`, a `CompositionRootStartupOrderTests` czyta tylko tekst `Start`: wpis `start` z innego miejsca (przed `Start`, ścieżka tylko w `Release`) przejdzie test i da czerwień kroku. Koszt zmiany to zero: check i tak biegnie w żywym biegu, bo `#1`, `#4`, `#5` są `live-only`. `reason`: `reads the user log after a run of the published MediaStation.exe --version; CompositionRootStartupOrderTests reads only the source text of Start, so a start entry written outside the version block passes it`.

**Decyzje (2026-12-03 (auto), Plan 3.3, ran on ALDER):**
- Nazwa `tools/test-coverage-map.ps1`: prefiks `check-` wciągnąłby skrypt do inwentarza checków, do runnera self-testów i do trybu ścisłego 3.22 jako „żywy check”.
- Przypadki ujemne biegną przez klasę xUnit w kroku `dotnet-test` (wzór `RunGatesSelfTestTests`, AD-20 „Self-testy”), w obu edycjach; wiersz `coverage-map` uruchamia tylko test mapy repo.
- Pozycja `desktop:` dostaje dziś tylko schemat: bijekcję dodają 3.20 i 3.21 razem z jej źródłem.
- `owner` tylko przy `gap`, jak `tests` tylko przy `covered` (kolumna „Required” schematu).
- Linia `MAP` z liczbami stoi w raporcie także przy FAIL testu mapy, gdy mapa się parsuje: autor widzi liczby przy czerwieni.
- Linie przypadków self-testu zostają w formacie `PASS <case>`: `Write-CaseResult` wchodzi w 3.4, a ten skrypt nie jest checkiem.

## Verification

**Commands:** (każdą zapisać w planie z kodem wyjścia i commitem; logi w `%TEMP%\mediastation-briefs\`)
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1` -- expected: exit 0, `MAP covered=2 live-only=4 gap=0`, ostatnia linia `MAPTEST PASS`.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS: 30 cases`, `PASS <case>` dla każdej z 30 nazw macierzy; potem `git status --short tools/coverage-map.json` (po commicie zmiany `#6`) bez wyjścia.
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, `SELFTEST PASS (32 cases)`, `PASS selftest all-pass`, `PASS selftest map-fail`, `PASS selftest no-map-line`.
- `node -e "const m=JSON.parse(require('fs').readFileSync('tools/coverage-map.json','utf8'));const s=m.items.find(i=>i.id==='check-release-package#6');console.log('items='+m.items.length+' six='+s.status);process.exit(m.items.length===6&&s.status==='live-only'&&!s.tests&&s.reason&&s.run?0:1)"` -- expected: exit 0, `items=6 six=live-only`.
- `git grep -n Invoke-MapStep -- tools tests` -- expected: exit 1 (brak trafień).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, 0 failed, 0 skipped; `CoverageMapTestScriptTests`, `RunGatesScriptTests` i `RunGatesSelfTestTests` wśród zaliczonych. Całe wyjście do `%TEMP%\mediastation-briefs\3.3-dev-test-<k>.log`; ścieżkę i każdy czerwony test zapisać w planie. Jeden bieg na stan kodu.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.3-dev *> $env:TEMP\mediastation-briefs\3.3-dev-gate.log` -- raz, przez dev, na końcu, po ostatnim commicie kodu; świeży `-Ref` (folder `%TEMP%\mediastation-briefs\3.3-dev-gate` nie istnieje przed biegiem; gdy istnieje, inny `-Ref`, DW-421) -- expected: exit 0, `PASS coverage-map <s> s`, `MAP covered=2 live-only=4 gap=0` przed ostatnią linią `GATE PASS`. Czas kroku `coverage-map` z tej linii zapisać w planie (AD-20 „Czas bramki”; krok zatwierdził Epic Lead 2026-12-03). `FAIL gate-mutex` to could-not-run, nie czerwień: zapisać, poczekać i powtórzyć raz z nowym `-Ref`.

**Live (not-applicable: live checks off):**
- Żywy bieg `tools/check-release-package.ps1 -Version 0.0.0-test.1` (pozycje `live-only` mapy, w tym nowe `#6`): `not-applicable`, powód `live checks off`; etap weryfikacji też jest wyłączony.

**Record of the runs (plan stage, ran on ALDER, B760 Pro RS/D4):** etap planu nie uruchomił testów ani bramki (tylko czytanie kodu), więc brak plików `3.3-plan-test-<k>.log`.

## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.3 full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `6bafb245ec0c5aab0bdf257e59f90c626ab48295`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem. Bez zmian kodu, bez testów, bez bramki.

**Decyzje (auto):** nazwa `tools/test-coverage-map.ps1`; przypadki ujemne przez klasę xUnit `CoverageMapTestScriptTests` w obu edycjach; pozycja `check-release-package#6` na `live-only` (przeniesienie z 3.2); pozycje `desktop:` dziś tylko schemat; `owner` tylko przy `gap`. Szczegóły i powody: `## Design Notes`.
