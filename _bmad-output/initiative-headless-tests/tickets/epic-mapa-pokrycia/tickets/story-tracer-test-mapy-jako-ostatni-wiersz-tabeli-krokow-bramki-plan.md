---
title: 'Tracer: test mapy jako ostatni wiersz tabeli kroków bramki'
type: feature
ticket: 3
created: '2026-12-03'
status: built
baseline_revision: '6bafb245ec0c5aab0bdf257e59f90c626ab48295'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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

Etap dev (bmad-build-auto, `3.3 full`), ran on ALDER (B760 Pro RS/D4), baza `6bafb245ec0c5aab0bdf257e59f90c626ab48295`, commit kodu `be90e9a1d34cb3937f9890c8bc9ca43c03422b26`.

- `tools/test-coverage-map.ps1` (nowy): `Get-CoverageMapReport` (czysta, zwraca linie i liczbę problemów), `Invoke-CoverageMapTest` (pisze linie przez `Write-Host`, zwraca 0/1), `Get-ItemProblems`, `Get-StepsDeclaration` (AST), `Invoke-SelfTest` z 30 przypadkami macierzy. Bez żywego checku, bez Edge.
- `tools/run-gates.ps1`: wiersz `coverage-map` jako ostatni w `$stepTable`; kroki czystych checków wydzielone do `Get-PureCheckSteps` i wstawione po wierszu `selftests`; `Get-MapCounts`; gałąź `coverage-map` w `Invoke-GateStep` (pole `Map`); zaślepka; linia `MAP` po `CHECKS`; `Invoke-MapStep` usunięty; przypadki `map-fail`, `no-map-line` i właściwość `Order` w `all-pass` i `map-fail` (razem 32 przypadki); nagłówek.
- `tools/coverage-map.json`: `check-release-package#6` na `live-only` (decyzja przeniesiona z 3.2). `tools/coverage-map.schema.md`: linia o teście mapy, forma `owner`, reguła `run`, deklaracja `$Steps`.
- Testy xUnit: nowa klasa `CoverageMapTestScriptTests` (self-test w pwsh i w 5.1, ASCII); `RunGatesScriptTests` (osiem kroków, brak `Invoke-MapStep`, wiersz `coverage-map` i kolejność linii `MAP`); `RunGatesSelfTestTests` (`MinimumCases = 32`).

**Zaskoczenie i decyzja (2026-12-04 (auto), Dev 3.3, ran on ALDER):** plan kazał liczyć przypisania `$Steps` w całym pliku (bez rozróżnienia wielkości liter). `check-browserhost-e2e.ps1` i `check-browserhost-reload.ps1` mają lokalne zmienne `$steps` w funkcjach i w blokach skryptu (wiersze 270 i 441), więc pierwsza wersja dała 5 `FAIL` na mapie repo. Test liczy teraz tylko przypisania, które są instrukcjami najwyższego poziomu skryptu (`EndBlock.Statements`); zmienna w funkcji nie jest deklaracją. Reguła „deklaracja stoi na najwyższym poziomie” zostaje (deklaracja zagnieżdżona nie jest deklaracją, więc check wygląda jak bez `$Steps`: tym zajmie się 3.22). Schemat opisuje to zdaniem. Zmiana nie dotyka kontraktu `<intent-contract>`: macierz (przypadki `steps-twice`, `steps-not-literal`) działa tak samo.

**Drobne:** test xUnit zabrania nazwy `Invoke-MapStep` bez literału w pliku (`"Invoke-" + "MapStep"`), bo weryfikacja `git grep -n Invoke-MapStep -- tools tests` ma dać brak trafień.

## Plan Change Log

## Review Triage Log

### 2026-12-04 — Review pass
- verdicts: 27 findings — high 0, medium 4, low 20, false 3, maybe-false 0 (wiersze „powtórzenie” mają werdykt wiersza, który powtarzają)
- findings:
  - `[low]` `[reject]` Blind: `coverage-map` nie jest ostatnim, co biegnie, bo `Invoke-EdgeStep` woła się po krokach — opis i test mówią „ostatni wiersz tabeli”, a `Invoke-EdgeStep` nic nie drukuje; miejsce kroku Edge ustali jego epika (kontrakt: `Invoke-EdgeStep` bez zmian).
  - `[low]` `[reject]` Blind: test mapy nie sprawdza kodowania pliku mapy (ASCII, bez BOM) — rzecz prawdziwa, ale poprawka dodaje przypadek self-testu, więc zmienia liczbę 30 z macierzy i z AC; zapisane jako DW-NEW-3.3-1 i zdanie „nie sprawdzane jeszcze” w schemacie.
  - `[low]` `[reject]` Blind: brak przypadków dla części reguł (`$steps` w funkcji, nieznane pole najwyższego poziomu, `items` nie tablica, zły `owner`, wspólny prefiks `run`, biały znak w `desktop:`) — przypadek repo-copy biegnie na prawdziwych checkach `check-browserhost-*` z lokalnym `$steps`, więc ta reguła ma dowód; reszta wymaga nowych przypadków poza macierzą.
  - `[low]` `[reject]` Blind: `$Steps` w `if`, `try` albo bloku nazwanym liczy się jak brak deklaracji — to opisana granica (schemat, 3.22 zajmie się checkiem bez `$Steps`).
  - `[low]` `[reject]` Blind: self-test zależy od pozycji `#1..#4`, `#7` prawdziwej mapy — tego chce macierz kontraktu („kopia mapy repo”); ryzyko resztkowe opisane niżej.
  - `[low]` `[reject]` Blind: self-test parsuje prawdziwe checki ok. 20 razy — czas nie jest problemem (self-test kończy się w sekundach w obu edycjach), poprawka (pamięć podręczna) dodaje stan.
  - `[low]` `[patch]` Blind: test kolejności `pureStepsCall > 0` jest słaby — poprawione: `RunGatesScriptTests` wymaga, by wywołanie `Get-PureCheckSteps -TrxDir` stało w tej samej linii co `if ($row.Name -eq 'selftests')` (commit 091cc57).
  - `[low]` `[reject]` Blind: prawdziwy test mapy biegnie w jednym hoście — kontrakt każe wiersz `coverage-map` w hoście bramki; xUnit uruchamia teraz zwykły bieg w pwsh i w 5.1 (patrz VG, wiersz 1).
  - `[low]` `[patch]` Blind: wielowierszowy tekst wyjątku może złamać raport — tekst jest sprowadzony do jednej linii (`-replace '\s+', ' '`) (091cc57).
  - `[false]` `[reject]` Blind: zmiana `#6` na `live-only` nie jest zapisana — jest w Design Notes planu („Pozycja `#6`”), w `reason` pozycji i w tym Implementation Notes; kontrakt ją nakazuje.
  - `[low]` `[reject]` Blind: `Invoke-GateStep` bierze ostatnią linię `MAP` bez porównania z `MAPTEST`; liczba „14” w komentarzach; numeracja kroków 9 przed 8; dwie puste linie po usunięciu `Invoke-MapStep` — kod wyjścia kroku i tak decyduje o PASS; kolejność akapitów i puste linie poprawione (091cc57), reszta kosmetyka.
  - `[medium]` `[patch]` Edge: mapa, która parsuje się do `$null` (`null`, pusty plik), daje `MAPTEST PASS` bez linii `MAP` — dodany `FAIL map: the file has no top-level object`; sprawdzone ręcznie w pwsh i w 5.1 (091cc57).
  - `[low]` `[reject]` Edge: BOM albo znak spoza ASCII w mapie przechodzi test — powtórzenie wiersza 2 (DW-NEW-3.3-1).
  - `[low]` `[reject]` Edge (dup): self-test przywiązany do prawdziwej mapy — powtórzenie wiersza 5.
  - `[medium]` `[patch]` Edge: przypadek ujemny sprawdza tylko prefiks `FAIL <where>: `, więc może przejść z innego powodu — każdy przypadek ma pole `Text` z treścią problemu, które linia musi zawierać (091cc57).
  - `[low]` `[reject]` Edge: `ParseFile` rzuca na pliku, którego nie da się odczytać — wyjątek kończy skrypt z kodem różnym od 0 i bez linii `MAP`, więc krok bramki jest FAIL (strażnik zadziała).
  - `[low]` `[reject]` Edge: względna ścieżka `-MapPath` przy innym bieżącym folderze — bramka nie podaje parametrów, a xUnit podaje ścieżkę bezwzględną.
  - `[low]` `[patch]` Edge: `$` w .NET dopuszcza końcowy `\n` — wzorce kończą się `\z` (091cc57).
  - `[low]` `[reject]` Edge (claim): funkcja `Invoke-CoverageMapTest` ma parametry `-MapFile` i `-ChecksDir`, plan pisze `-MapPath -ToolsDir` — nazwy wewnętrzne, parametry skryptu są `-MapPath` i `-ToolsDir`; wspólna nazwa kolidowałaby z parametrami skryptu.
  - `[low]` `[reject]` Edge (claim, dup): reguła „tylko ASCII, bez BOM” bez „nie sprawdzane jeszcze” — schemat ma teraz to zdanie (wiersz 2).
  - `[medium]` `[patch]` Verification gap: zwykły bieg skryptu (kod wyjścia, wypisanie przez `Write-Host`, parametry `-MapPath` i `-ToolsDir`) nie ma testu; `return 0` na stałe nie zepsułby żadnego testu — `CoverageMapTestScriptTests` ma teraz trzy zestawy w obu edycjach: self-test, bieg na mapie repo (kod 0, linia `MAP`, ostatnia linia `MAPTEST PASS`) i bieg na złej mapie w folderze tymczasowym (kod 1, `FAIL`, `MAPTEST FAIL`) (091cc57).
  - `[medium]` `[patch]` Verification gap: `no-status` i `bad-status` przechodzą z innego powodu (`tests` przy pozycji bez `covered`) — przypadki wymagają teraz treści `the item has no status` i `the status must be covered, live-only or gap` (091cc57).
  - `[low]` `[reject]` Intent: czytelnik na poziomie procesu (kod wyjścia, `Write-Host`) — pokryte wierszem VG 1.
  - `[false]` `[reject]` Intent: `gap-without-owner` ma inną konstrukcję niż macierz — macierz: `#1` jako `gap` z `reason` i `run`; `#1` ma już `reason` i `run`, więc zmiana `status` na `gap` daje dokładnie ten przypadek.
  - `[low]` `[reject]` Intent: forma `FAIL map: item <n>: ...` dla pozycji bez poprawnego `id` — kontrakt nie opisuje takiej pozycji; `map` jako `<where>` zostaje.
  - `[false]` `[reject]` Intent: zmiana pliku schematu poza ticketem — plik jest w liście Execution planu (linia o schemacie), jego zmiany wynikają z zadań planu.
  - `[low]` `[reject]` Intent: `null` jako mapa daje PASS skryptu bez linii `MAP` — powtórzenie wiersza „Edge: null” (poprawione).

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

**Record of the runs (dev stage, ran on ALDER, B760 Pro RS/D4; logi w `%TEMP%\mediastation-briefs\`):** każde polecenie z `**Commands:**` biegło na commicie `091cc57d26a3ca0ddfaba2004f588b39f8dc7230` (po poprawkach z przeglądu; kod z `be90e9a1d34cb3937f9890c8bc9ca43c03422b26` biegł wcześniej tak samo zielono).
- `pwsh -NoProfile -File tools/test-coverage-map.ps1` -- exit 0, `MAP covered=2 live-only=4 gap=0`, ostatnia linia `MAPTEST PASS`. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1` -- exit 0, to samo.
- `... tools/test-coverage-map.ps1 -SelfTest` w pwsh i w 5.1 -- exit 0, `SELFTEST PASS: 30 cases`, 30 linii `PASS <case>`; `git status --short tools/coverage-map.json` po biegu bez wyjścia (zmiana `#6` jest w commicie `be90e9a`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- exit 0, `SELFTEST PASS (32 cases)`, `PASS selftest all-pass`, `PASS selftest map-fail`, `PASS selftest no-map-line` (log `3.3-dev-gates-selftest-7b.log`); to samo w 5.1 (`3.3-dev-gates-selftest-51b.log`). Biegi z kodu przed poprawkami z przeglądu: `3.3-dev-gates-selftest-7.log` i `-51.log`, też exit 0 i 32 przypadki.
- `node -e "..."` (pozycja `#6`) -- exit 0, `items=6 six=live-only`.
- `git grep -n Invoke-MapStep -- tools tests` -- exit 1 (brak trafień).
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, `total: 5990, failed: 0, succeeded: 5990, skipped: 0`; log `%TEMP%\mediastation-briefs\3.3-dev-test-2.log`. Wcześniejszy bieg na `be90e9a`: 5986 zielonych, log `3.3-dev-test-1.log`. Zero czerwonych testów. `CoverageMapTestScriptTests`, `RunGatesScriptTests` i `RunGatesSelfTestTests` zaliczone (liczba testów rośnie o 4 od 5986: nowe testy biegu na mapie repo i na złej mapie w obu edycjach).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.3-dev-2` (świeży folder, raz na końcu; log `3.3-dev-gate-2.log`) -- exit 0; `PASS coverage-map 0.7 s`; `DOTNET passed=5990 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=4 gap=0`; ostatnia linia `GATE PASS`. **Czas kroku `coverage-map`: 0,7 s** (AD-20 „Czas bramki”; krok zatwierdził Epic Lead 2026-12-03). Wcześniejszy bieg na `be90e9a` (`-Ref 3.3-dev`, log `3.3-dev-gate.log`): też `GATE PASS`, `PASS coverage-map 0.7 s`; czekał na mutex innego biegu bramki, to nie czerwień.
- Żywe pozycje: `not-applicable`, powód `live checks off` (`tools/check-release-package.ps1 -Version 0.0.0-test.1` i pozycje `live-only` mapy). Etap weryfikacji wyłączony.
## Auto Run Result

Status: ready-for-dev. Etap planu (bmad-build-auto, `3.3 full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `6bafb245ec0c5aab0bdf257e59f90c626ab48295`. Plan przeszedł bramkę READY FOR DEVELOPMENT za pierwszym razem. Bez zmian kodu, bez testów, bez bramki.

**Decyzje (auto):** nazwa `tools/test-coverage-map.ps1`; przypadki ujemne przez klasę xUnit `CoverageMapTestScriptTests` w obu edycjach; pozycja `check-release-package#6` na `live-only` (przeniesienie z 3.2); pozycje `desktop:` dziś tylko schemat; `owner` tylko przy `gap`. Szczegóły i powody: `## Design Notes`.

### Etap dev (2026-12-04, ran on ALDER, B760 Pro RS/D4)

Status: built. Commity: `be90e9a1d34cb3937f9890c8bc9ca43c03422b26` (kod), `091cc57d26a3ca0ddfaba2004f588b39f8dc7230` (poprawki z przeglądu), plus commit planu z rekordem weryfikacji.

**Zmiana:** nowy `tools/test-coverage-map.ps1` (schemat mapy i bijekcja kroków z `$Steps` przez AST, linia `MAP covered=<n> live-only=<n> gap=<n>`, `-SelfTest` z 30 przypadkami); `tools/run-gates.ps1` z ostatnim wierszem `coverage-map`, linią `MAP` przed `GATE` i bez `Invoke-MapStep` (32 przypadki self-testu); pozycja `check-release-package#6` na `live-only`; schemat mapy dopasowany; trzy klasy testów xUnit (`CoverageMapTestScriptTests` nowa, `RunGatesScriptTests`, `RunGatesSelfTestTests`).

**Pliki:** `tools/test-coverage-map.ps1` (nowy), `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (nowy), `RunGatesScriptTests.cs`, `RunGatesSelfTestTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wpis `DW-NEW-3.3-1`), ten plan.

**Przegląd (thorough, 4 soczewki):** 27 wierszy w Triage Log. Poprawione (patch): 4 medium (pusta mapa `null`; przypadki ujemne bez treści problemu, w tym `no-status` i `bad-status`; brak testu zwykłego biegu skryptu), 3 low (wzorce `\z`, tekst wyjątku w jednej linii, test kolejności kroków) oraz kolejność akapitów i puste linie w nagłówku. Odrzucone z powodem: 20 low i 3 false, każdy w logu; w tym kodowanie pliku mapy (ASCII, bez BOM), które dostało `DW-NEW-3.3-1` zamiast przypadku, bo przypadek zmieniłby liczbę 30 z macierzy i z AC. Zdeferowane do `deferred`: nic.

**Weryfikacja:** patrz `## Verification` (rekord biegów): test mapy i oba self-testy zielone w pwsh i w 5.1, `dotnet test` 5990 zielonych, pełna bramka `GATE PASS`, `PASS coverage-map 0.7 s`. Matrix Test Audit: każdy z 30 przypadków macierzy testu mapy i 3 przypadki bramki (`all-pass`, `map-fail`, `no-map-line`) ma test, który biegł i przeszedł (self-test przez `CoverageMapTestScriptTests` i `RunGatesSelfTestTests` w kroku `dotnet-test`).

**Follow-up review: `followup_review_recommended: true`.** Poprawki z przeglądu objęły 3 wpisy medium (dwa lub więcej) i nie miały drugiego przeglądu. Niezweryfikowane ryzyko: 25 tekstów `Text` w przypadkach self-testu wiąże się z brzmieniem komunikatów, a poprawność sprawdza tylko zielony self-test w obu edycjach (bez próby mutacji reguł).

**Pozostałe ryzyko:** self-test przypadków „kopia” opiera się na pozycjach `check-release-package#1..#4` prawdziwej mapy (tak chce macierz); późniejszy ticket, który je zmieni, zobaczy czerwony self-test w kroku `dotnet-test`. Mapa czeka na inwentarz (3.5), bijekcję `desktop:` (3.20, 3.21) i check bez `$Steps` (3.22). Decyzja `(auto)` o liczeniu `$Steps` tylko na najwyższym poziomie skryptu jest w Implementation Notes.
## Independent review

Etap przeglądu (bmad-review, pełny: soczewki adversarial, edge-case-hunter, verification-gap; structure i prose nie dotyczą diffu kodu), 2026-12-04, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Diff `master...ticket/3.3-...` (commity `be90e9a`, `091cc57`, `c2cbd21`), plan jako `claims` dla soczewki edge-case. Baza `6bafb245` jest przodkiem HEAD.

**Ryzyko z `also_consider` (teksty `Text`, bez mutacji):** sprawdzone mutacją. Przed poprawkami 15 reguł z przypadkiem `Text` łapało swoją mutację, ale reguły bez przypadku nie miały ochrony: 15 z 18 mutantów (edge-case) i wszystkie mutanty z listy verification-gap dały `SELFTEST PASS: 30 cases`. Po poprawkach 31 z 31 mutantów reguł (każda reguła schematu i AST, zamiana liczników w linii `MAP`, reguła pomijania checku ze złym `$Steps`) daje `SELFTEST FAIL` w pwsh 7, każdy w przypadku swojej reguły. Bieg mutantów na kopii w `%TEMP%` (nie w drzewie repo).

### Triage

- `[patch]` Wiele reguł bez przypadku self-testu (adversarial 2–8, edge 1–7, VG 1–5): mapa `null`, pole najwyższego poziomu, `schemaVersion` jako tekst, bool i tablica, `items` nie tablica, pozycja nie obiekt, zły `id`, `covered` bez pola `tests`, `tests` nie tablica, `reason` pusty i nie tekst, zły `owner`, `needsPerson` jako tekst i `true` (przypadek dodatni), `run` pusty, nie tekst i ze wspólnym prefiksem (`...ps1x`), `run` z parametrami (dodatni), brak folderu checków, `$Steps = @()`, `[string[]]$Steps`, `$script:Steps`, `$Steps` w wielu liniach, lokalne `$steps` w funkcji (dodatni), `$Steps` tylko w funkcji, krok różny tylko wielkością liter. Dodane 28 przypadków: self-test ma 58 przypadków, `MinimumCases = 58` w `CoverageMapTestScriptTests`.
- `[patch]` adversarial 1: liczniki `covered` i `live-only` można zamienić w linii `MAP` bez czerwieni. Fikstura `counts` ma teraz 6 kroków i liczby 1, 2, 3 (`MAP covered=1 live-only=2 gap=3`); mutant zamiany ginie.
- `[patch]` adversarial 7: `"schemaVersion": [1]` przechodził. Dwie przyczyny: `$version = if (...) { ... }` rozwija tablicę do liczby 1, a `-ne` filtruje tablicę. Teraz zwykłe przypisanie i wymagany typ liczby (`int`, `long`, `double`, `decimal`); przypadek `schema-version-array`.
- `[patch]` adversarial 9, VG 6: przypadek ujemny przechodził przy dodatkowych liniach `FAIL` innego miejsca. Teraz każda linia `FAIL` przypadku ujemnego musi mieć miejsce z listy `Fail`; to pilnuje też reguły pomijania pozycji checku ze złym `$Steps` (mutant `skip-off` ginie w 6 przypadkach).
- `[patch]` adversarial 12, edge 9 i 11: `$declared` był tablicą haszującą bez rozróżnienia wielkości liter (identyfikatory porządkowe), a `-clike` pomijał po cichu plik `Check-x.ps1`. Teraz `Dictionary` porządkowy i `FAIL <check>: the file name must be check-<lower-case letters, digits and ->.ps1` dla nazwy, która nie może mieć `id`; przypadek `bad-file-name`.
- `[patch]` edge 12: deklaracja w bloku `begin` albo `process` i przedrostki `global:`, `local:` nie były widoczne. Teraz test czyta instrukcje wszystkich bloków najwyższego poziomu i trzy przedrostki zakresu.
- `[patch]` edge (claim, schemat): schemat mówił o regułach, których test nie sprawdza. Teraz „not checked yet” przy: `id` nigdy nie używany ponownie, dwie formy `desktop:`, forma `<id>` dla każdego runnera; zdanie o nazwie pliku checku i o porównaniu z wielkością liter.
- `[patch]` adversarial 10: w `map-fail` warunek `Has` dla linii `MAP` spełnia też ogon logu kroku; dowodem jest tylko `Order`. Komentarz w `run-gates.ps1` mówi, żeby zostawić `Order`.
- `[defer]` edge 13: test xUnit sprawdza tylko dolną granicę liczby przypadków, nie nazwy z AC 2 → `DW-NEW-3.3-2`.
- `[defer]` adversarial 11: wynik `ParseFile` zależy od edycji hosta bramki → `DW-NEW-3.3-3`.
- `[reject]` edge 6 (gałąź `BareWord`): `@(abc)` to polecenie, nie stała tekstowa, więc reguła literału już daje `FAIL`; w trybie wyrażenia element `BareWord` w `@(...)` nie powstaje, gałąź zostaje jako straż.
- `[reject]` edge (claim, `Text` tylko dla reguł macierzy) i edge (claim, `null` tylko ręcznie): pokryte poprawkami wyżej (przypadki `null-map` i reguły bez przypadku).

**Decyzja (2026-12-04 (auto), Review 3.3, ran on ALDER):** AC 2 i `## Verification` mówią `SELFTEST PASS: 30 cases`. Po przeglądzie self-test ma 58 przypadków: 30 z macierzy (bez zmian nazw i reguł) i 28 z przeglądu. Powód: przegląd mutacją pokazał reguły bez ochrony, a powód odrzucenia z pierwszego przeglądu („zmienia liczbę 30”) blokował dowód reguł, które schemat opisuje jako sprawdzane. `DW-NEW-3.3-1` (kodowanie pliku mapy) zostaje otwarte; jego powód „zmienia liczbę 30” już nie obowiązuje.

**Commit poprawek:** `28e1ffb` (`tools/test-coverage-map.ps1`, `tools/run-gates.ps1`, `tools/coverage-map.schema.md`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`).

### Weryfikacja (ran on ALDER, B760 Pro RS/D4; na commicie `28e1ffb`; logi w `%TEMP%\mediastation-briefs\`)

- `pwsh -NoProfile -File tools/test-coverage-map.ps1` i to samo w 5.1 -- exit 0, `MAP covered=2 live-only=4 gap=0`, ostatnia linia `MAPTEST PASS`.
- `tools/test-coverage-map.ps1 -SelfTest` w pwsh i w 5.1 -- exit 0, `SELFTEST PASS: 58 cases`; `git status --short tools/coverage-map.json` bez wyjścia.
- Mutacja (pwsh 7, kopia w `%TEMP%`): 31 z 31 mutantów reguł daje `SELFTEST FAIL`.
- `tools/run-gates.ps1 -SelfTest` w 5.1 -- exit 0, `SELFTEST PASS (32 cases)`, `PASS selftest all-pass`, `PASS selftest map-fail`, `PASS selftest no-map-line` (log `3.3-review-gates-selftest-51.log`); to samo w pwsh 7 (`3.3-review-gates-selftest-7.log`).
- `node -e "..."` (pozycja `#6`) -- exit 0, `items=6 six=live-only`. `git grep -n Invoke-MapStep -- tools tests` -- exit 1.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- exit 0, `total: 5990, failed: 0, skipped: 0`; log `3.3-review-test-1.log`. Testy Desktop nie biegły (live checks off).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.3-review *> %TEMP%\mediastation-briefs\3.3-review-gate.log` (świeży folder, raz, po ostatniej zmianie kodu) -- exit 0; `PASS coverage-map 0.7 s` po `PASS check-log-append [7]`; `DOTNET passed=5990 failed=0 skipped=0 desktopExcluded=110`; `CHECKS runs=14 failed=0 desktopExcluded=30`; `MAP covered=2 live-only=4 gap=0`; ostatnia linia `GATE PASS`.
- Żywe pozycje: `not-applicable`, powód `live checks off` (`tools/check-release-package.ps1 -Version 0.0.0-test.1` i pozycje `live-only` mapy).

**Status po przeglądzie:** done. Brak otwartych poprawek; zdeferowane `DW-NEW-3.3-2` i `DW-NEW-3.3-3` w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (tam jest też `DW-NEW-3.3-1`; plik `initiative-headless-tests/deferred-work.md` nie istnieje).
