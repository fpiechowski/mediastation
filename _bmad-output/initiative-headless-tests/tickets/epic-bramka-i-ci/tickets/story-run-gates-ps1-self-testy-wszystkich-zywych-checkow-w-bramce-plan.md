---
title: 'run-gates.ps1: self-testy wszystkich żywych checków w bramce'
type: feature
ticket: '5'
created: '2026-12-03'
status: ready-for-dev
baseline_revision: '9c67491991a6ae694e2a90ef013582203fbcc80c'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/tools/run-gates.ps1'
  - '{project-root}/tools/run-all-check-selftests.ps1'
  - '{project-root}/tests/MediaStation.Core.Tests/RunGatesScriptTests.cs'
warnings: [multiple-goals]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Bramka `tools/run-gates.ps1` (ticket 2.4) nie uruchamia self-testów checków ani `node --test`, więc R10 nie ma strażnika, a asercja DW-217 żyje tylko w tekście `merge_checks`. Runner `run-all-check-selftests.ps1` drukuje wynik checku tylko przy FAIL, więc z jego wyniku nie da się sprawdzić linii DW-217. Dodatkowo (zakres z briefu, 2026-12-03 (auto)): parser linii `Discovered` nie zna formy jednego assembly (`Discovered <n> tests.`), więc lista z jednego projektu daje fałszywy FAIL.

**Approach:** Siódmy krok bramki `selftests` woła `run-all-check-selftests.ps1` (ten sam host) z nowym parametrem `-OutputDir <LogDir>\selftests`, który zostawia pliki wyniku każdego biegu. Po kroku bramka czyta pliki `check-netflix-pause` obu edycji i daje FAIL przy linii DW-217 albo przy braku plików. Parser `Discovered` dostaje obie formy linii sumy. `-SelfTest` bramki dostaje przypadki na stubach.

## Boundaries & Constraints

**Always:**
- `$stepTable` dostaje siódmy wiersz, ostatni, w jednej linii jak pozostałe: `Name = 'selftests'`, `Tool = 'shell'` (program = `Get-ShellPath`, ten sam host co bramka), `Dir = 'repo'`, `Args` = `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\run-all-check-selftests.ps1" -OutputDir "{selftests}"`. `Get-GateSteps` podstawia `{tools}` (`<repo>\tools`) i `{selftests}` (`<LogDir>\selftests`). Bez `-ToolsDir`, bez listy checków: nowy check wchodzi przez regułę AST runnera.
- Folder `<LogDir>\selftests` bramka czyści przed pierwszym krokiem, tak jak `trx`.
- Krok drukuje `PASS|FAIL selftests <s> s` przez `Write-StepVerdict` i wchodzi do `GATE` jak każdy krok. Pełny wynik konsoli runnera (`PASS|FAIL <check> [5.1|7]`, `PASS|FAIL node --test`, `SELFTESTS …`) leży w `<LogDir>\selftests.log`.
- Asercja DW-217, w `Invoke-GateStep` dla kroku `selftests`, bez drugiego biegu self-testu: dla edycji `5.1` i `7` plik `<LogDir>\selftests\check-netflix-pause-<edycja>.out.txt` musi istnieć (strażnik: brak pliku = FAIL kroku, powód z nazwą pliku), a tekst plików `.out.txt` i `.err.txt` tej edycji nie może zawierać `info: title id not applicable: node is not available` (trafienie = FAIL kroku, powód zaczyna się od `DW-217:` i nazywa plik). Literał linii i nazwa `check-netflix-pause` są w skrypcie raz, jako stałe.
- Powody FAIL kroku `selftests` łączą się: kod wyjścia runnera i problem DW-217 trafiają do raportu oba.
- `run-all-check-selftests.ps1`: jedyna zmiana to opcjonalny `-OutputDir`. Z nim runner pisze pliki `<check>-<edycja>.out.txt`/`.err.txt` i `node-test.out.txt`/`.err.txt` do tego folderu (tworzy go, gdy nie istnieje) i go nie usuwa. Bez niego zachowanie jak dziś (folder tymczasowy, usuwany w `finally`). Blok pomocy dostaje `.PARAMETER OutputDir`. Plik zostaje czystym ASCII.
- `Get-DiscoveredCount` bierze ostatnią linię sumy w jednej z dwóch form: `Discovered <n> test(s) in <m> assembly|assemblies.` albo `Discovered <n> test(s).`. Linia jednego assembly (`Discovered <n> tests in assembly - <ścieżka> …`) nie jest sumą. Brak linii sumy dalej daje FAIL `dotnet-list-desktop` i `desktopExcluded=n/a`. `desktopExcluded=0` to stan poprawny (PASS).
- `-SelfTest`: każdy krok w trybie stubu, także `selftests` (stub pisze pliki `check-netflix-pause-*.out.txt` i kończy się kodem przypadku). Przypadek `all-pass` sprawdza dodatkowo, że `<folder przypadku>\gate\selftests.log` zawiera `stub selftests (all-pass)` (dowód w biegu, że self-test nie woła runnera).
- Pomoc bramki (`.SYNOPSIS`, `.DESCRIPTION`) opisuje krok 7, folder `selftests`, asercję DW-217 i dwie formy linii `Discovered`. Skrypt zostaje czystym ASCII, parsuje się w 5.1 i 7.

**Never:**
- Nie pisać w `tools/run-gates.ps1` tekstu `check-<nazwa>.ps1` (test C# `check-[A-Za-z0-9-]+\.ps1`), `msedge`, `MediaStation.exe`, `MediaStation.App.exe`; nie wołać checku wprost.
- Nie definiować funkcji o nazwie z `$moved` w `tools/check-checks-module.ps1:125` ani `Get-RunEntries`.
- Nie zmieniać `tools/check-checks-module.ps1` (ticket 2.6 go zmienia; zawiera dziś czerwony `fetch-interceptor-live`, scope 2.6), `merge_checks`, `.github/workflows/*`, `src/**`, csproj, innych `tools/*.ps1`.
- Nie dodawać kroku czystych testów `check-*` ani `-NoDesktop` (ticket 2.6), reportera `node --test` dla mapy (epic-mapa-pokrycia), parametru wyboru kroków.
- Nie uruchamiać aplikacji, Edge, konta ani `tools/check-*` żywego biegu; testy .NET tylko `--filter "Category!=Desktop"`.

## I/O & Edge-Case Matrix

Przypadki `-SelfTest` (stub, bez dotnet, npm i runnera). 11 przypadków z 2.4 zostaje; `all-pass` dostaje `PASS selftests`, `no-list-line` dostaje mocniejszy fixture. Razem 15.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| all-pass (zmieniony) | jak w 2.4; stub `selftests` exit 0, pliki pauzy 5.1 i 7 bez linii DW-217 | 7 linii `PASS <krok>` (z `PASS selftests`), `GATE PASS`, exit 0; `gate\selftests.log` ma `stub selftests (all-pass)` | brak |
| dw217 | jak all-pass; `check-netflix-pause-7.out.txt` ma linię `info: title id not applicable: node is not available` | `FAIL selftests`, linia z `DW-217:`, `GATE FAIL`, exit ≠ 0; brak `FAIL dotnet-test` | brak |
| no-pause-output | stub `selftests` exit 0 bez plików `check-netflix-pause-*` | `FAIL selftests`, `GATE FAIL`, exit ≠ 0 | strażnik, który nic nie znalazł, pada |
| zero-desktop | lista: tekst z ALDER (dwie linie `Discovered 0 tests in assembly - …` i `Discovered 0 tests in 2 assemblies.`) | `PASS dotnet-list-desktop`, `desktopExcluded=0`, `GATE PASS`, exit 0 | brak |
| one-assembly | lista: `Discovered 1 test in assembly - C:\probe\Probe.Tests.dll (net10.0\|x64)` i `Discovered 1 test.` | `PASS dotnet-list-desktop`, `desktopExcluded=1`, `GATE PASS`, exit 0 | brak |
| no-list-line (zmieniony) | lista: tylko `Discovered 2 tests in assembly - C:\probe\Probe.Tests.dll (net10.0\|x64)`, bez linii sumy | `FAIL dotnet-list-desktop`, `desktopExcluded=n/a`, `GATE FAIL`, exit ≠ 0 | brak |

</intent-contract>

## Code Map

- `tools/run-gates.ps1` (z 2.4, 452 linie) -- `$stepTable` :75-82 (każdy wiersz w jednej linii; test C# czyta linie z `Tool = '` i `Name = '`); `Get-DiscoveredCount` :177-183 (regex dziś `Discovered\s+(\d+)\s+tests?\s+in\s+\d+\s+assemblies?`, nie łapie `Discovered 6 tests.`); `Get-StubScript` :192-225 (dodać parametr folderu `selftests` i przypadki); `Get-GateSteps` :227-247 (dodać `Tool = 'shell'` i podstawienia); `Invoke-GateStep` :263-299 (tu asercja DW-217, wzór gałęzi `dotnet-list-desktop`); `Invoke-SelfTest` :337-406 (tablica `$cases`, pola `Has`/`Not`; dodać pole sprawdzenia pliku logu); czyszczenie `trx` :430; `Read-LogText` :137 do czytania plików.
- `tools/run-all-check-selftests.ps1` -- `param` :38-42; `$tempDir` :146 i `Remove-Item` w `finally` :182 (jedyne miejsca zmiany: `-OutputDir` zamiast folderu tymczasowego, bez usuwania); nazwy plików :158-159 (`<check>-<edycja>.out.txt`) i :174 (`node-test.*`). Konsola runnera drukuje wynik checku tylko przy FAIL (:120-125), stąd `-OutputDir`. `-List` dziś: 25 checków (ALDER, `9c67491`), w tym `check-netflix-pause`; node v24.22.0.
- `tools/check-netflix-pause.ps1:1327` -- źródło linii `info: title id not applicable: node is not available` (bez `node` w PATH).
- `tools/check-checks-module.ps1:527-610` -- przypadki `selftest-runner-*` testują runner przez `-ToolsDir`; po zmianie bez `-OutputDir` muszą zostać zielone (zachowanie bez zmian). Nie edytować; dev go nie uruchamia (okno WinForms, zrzut ekranu i `fetch-interceptor-live` z Edge na porcie 9228; ten ostatni pada na master, scope 2.6). Biegnie w `merge_checks` przy scaleniu.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` :12, anker ostatniego kroku `Name = 'npm-test'` :49, lista zakazanych :85 (zawiera dziś `run-all-check-selftests`), regex `check-…\.ps1` :90.
- Fakty z planowania (ALDER, `9c67491`, `dotnet build MediaStation.slnx` exit 0, potem tylko listowanie, bez wykonania testów; pliki w `%TEMP%\mediastation-briefs\2.5-plan-probe\`):
  - `dotnet test MediaStation.slnx --no-build --list-tests --filter "Category=NoSuchTrait" --ignore-exit-code 8` -- exit 0; wynik: `Discovered 0 tests in assembly - …App.Tests.dll (net10.0|x64)`, to samo dla Core.Tests, potem `Discovered 0 tests in 2 assemblies.`. Bez `--ignore-exit-code 8`: exit 8. Dzisiejszy parser daje więc `desktopExcluded=0` (przypadek odroczony z 2.4 nie jest czerwony na tym rozwiązaniu).
  - `dotnet test --project tests/MediaStation.Core.Tests --no-build --list-tests --filter "Category=NoSuchTrait" --ignore-exit-code 8` -- exit 0, linia sumy `Discovered 0 tests.`; z filtrem na `RunGatesScriptTests`: `Discovered 6 tests.`. Ta forma (jeden projekt) nie pasuje do dzisiejszego regexu: to jest poprawka odroczenia.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/run-all-check-selftests.ps1` -- dodać `-OutputDir` według Boundaries (pomoc, `param`, folder, brak usuwania przy `-OutputDir`) -- jedyne wyjście, z którego bramka czyta DW-217.
- [ ] `tools/run-gates.ps1` -- wiersz `selftests`, podstawienia `{tools}`/`{selftests}`, czyszczenie folderu, asercja DW-217 z łączeniem powodów, nowy `Get-DiscoveredCount`, stuby i przypadki macierzy I/O (15), sprawdzenie `selftests.log` w `all-pass`, pomoc -- R10, DW-217, odroczenie 2.4.
- [ ] `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs` -- `ExpectedSteps` = siedem kroków z `selftests` na końcu; anker ostatniego kroku = `Name = 'selftests'`; z listy zakazanych usunąć `run-all-check-selftests`; nowy test: dokładnie jeden wiersz kroku nazywa `run-all-check-selftests.ps1`, to wiersz `selftests`, ma `-OutputDir` i nie ma `-ToolsDir`; tekst funkcji `Invoke-SelfTest` (od `function Invoke-SelfTest` do następnej linii `function ` albo `if ($SelfTest)`) nie zawiera `run-all-check-selftests`; skrypt zawiera literał `'info: title id not applicable: node is not available'` -- Verify 2, 3, 5.
- [ ] ten plan (`## Implementation Notes`, `## Verification`) -- rekord poleceń (polecenie, exit, commit, liczby, ścieżka logu), czas kroku `selftests`, każdy czerwony test pełnego biegu z wpisem DW (nowy wpis DW dla testu bez wpisu).

**Acceptance Criteria:**
- Given drzewo z zadaniami, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest`, a potem to samo w `powershell -NoProfile -ExecutionPolicy Bypass`, then każdy bieg daje exit 0, 15 linii `PASS selftest <przypadek>` i `SELFTEST PASS (15 cases)` (Verify 3, 5; odroczenie 2.4).
- Given drzewo z zadaniami na ALDER, when biegnie raz `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.5`, then wynik ma `PASS <krok>` dla 7 kroków (w tym `PASS selftests`), `DOTNET … failed=0 skipped=0 desktopExcluded=110` (inna liczba tylko z wyjaśnieniem), `GATE PASS`, exit 0; `<LogDir>\selftests.log` ma linie `PASS <check> [5.1]` i `[7]` dla 25 checków (albo aktualnej liczby z `-List`) i `PASS node --test`; `<LogDir>\selftests\` ma `check-netflix-pause-5.1.out.txt` i `-7.out.txt` (Verify 1, 4).
- Given tymczasowy plik `tools/check-zz-gate-probe.ps1` z `param([switch]$SelfTest)` (bez commitu), when biegnie `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -List`, then lista zawiera `check-zz-gate-probe`; po usunięciu pliku `git status --porcelain` nie ma go (Verify 2; skrypt bramki bez edycji, bo wiersz kroku nie ma listy ani `-ToolsDir`, co trzyma test C#).
- Given folder tymczasowy z jednym checkiem `check-a.ps1` (`param([switch]$SelfTest)`, drukuje `probe line`, exit 0), when biegnie `pwsh -NoProfile -File tools/run-all-check-selftests.ps1 -ToolsDir <folder> -OutputDir <folder>\out`, then exit 0 i `<folder>\out\check-a-5.1.out.txt` oraz `check-a-7.out.txt` zawierają `probe line`; bez `-OutputDir` exit 0 i w `%TEMP%` nie zostaje nowy folder `run-all-check-selftests-*`.
- Given zbudowane drzewo, when biegnie `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"`, then exit 0, wszystkie zielone.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Dlaczego `-OutputDir`, a nie asercja na konsoli runnera: runner drukuje wynik checku tylko przy FAIL, a DW-217 to linia `info:` przy PASS (bez `node` check pauzy przechodzi). Ticket dopuszcza „minimalne wyjście do pliku”; zmiana dotyka tylko folderu plików, które runner i tak pisze. Strażnik „brak pliku = FAIL” pilnuje też samego `-OutputDir`, więc osobny przypadek w `check-checks-module.ps1` nie jest potrzebny (ten plik zmienia ticket 2.6).

Odroczenie z 2.4 (zakres z briefu): na rozwiązaniu z dwoma projektami testów platforma drukuje przy zerze `Discovered 0 tests in 2 assemblies.`, więc bramka dałaby `desktopExcluded=0`. Słaby punkt to forma jednego assembly `Discovered <n> tests.`, a ta pojawi się, gdy testy `Desktop` zostaną w jednym projekcie albo bramka wyliczy jeden projekt. Parser zna obie formy; przypadki `zero-desktop` i `one-assembly` to dowód.

Decyzje (2026-12-03 (auto), Plan 2.5): krok `selftests` jest ostatnim wierszem tabeli (AD-20 stawia self-testy po krokach `web/`; ticket 2.6 dopisze swój krok po nim); runner biegnie w hoście bramki (sam uruchamia obie edycje); limit kroku to wspólny `-StepTimeoutMinutes` (60; runner ma własny limit 30 min na bieg, 11.18 mierzył ok. 7 min całości); asercja DW-217 sprawdza obie edycje, bo `merge_checks` wymaga braku linii w każdym biegu.

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` -- expected: exit 0, 15 × `PASS selftest`, `SELFTEST PASS (15 cases)`, czas biegu bez runnera (rzędu 1 min, nie kilku).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest` -- expected: to samo w Windows PowerShell 5.1.
- `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~RunGatesScriptTests"` -- expected: exit 0, wszystkie zielone.
- Polecenie AST `single-source` z planu 2.4 (`## Verification`, czwarta pozycja) na `tools/run-gates.ps1` i na `tools/run-all-check-selftests.ps1` -- expected: `defs=<n> moved=79` i nic więcej, exit 0.
- Sonda `-List` z `tools/check-zz-gate-probe.ps1` i sonda `-OutputDir` na folderze tymczasowym (AC 3 i 4) -- expected: jak w AC; sonda usunięta, `git status --porcelain` czysty poza zmianami ticketu.
- `dotnet test MediaStation.slnx --no-build --list-tests --filter "Category=NoSuchTrait" --ignore-exit-code 8` -- expected: exit 0, ostatnia linia `Discovered 0 tests in 2 assemblies.` (fakt dla fixture `zero-desktop`; tylko listowanie).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.5 *> <log z briefu etapu, np. %TEMP%\mediastation-briefs\2.5-dev-test-<k>.log>` (raz; to pełny bieg `dotnet test --filter "Category!=Desktop"` etapu i jedyny bieg self-testów) -- expected: jak AC 2. Zapisać polecenie, exit, commit, liczby, czas `selftests`, ścieżkę logu i `-LogDir`; każdy czerwony test lub check nazwać z wpisem DW.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych: self-testy nie uruchamiają aplikacji, Edge z oknem ani konta (AD-20). `tools/check-*` żywe, testy `Category=Desktop` i `tools/check-checks-module.ps1` (okno WinForms, Edge na porcie 9228) -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev (Plan 2.5, 2026-12-03, ran on ALDER (B760 Pro RS/D4); route `full` pinned; halt after planning).

- Bez zmian kodu. Bez pełnego biegu testów, więc bez logów `2.5-plan-test-<k>.log` i bez czerwonych testów do zapisania. Biegi tej sesji: `dotnet build MediaStation.slnx` (exit 0), trzy listowania `--list-tests` (bez wykonania testów), `run-all-check-selftests.ps1 -List` (25 checków, exit 0). Fakty w Code Map; pliki w `%TEMP%\mediastation-briefs\2.5-plan-probe\`.
- `warnings: [multiple-goals]`: zakres z briefu (parser linii `Discovered`, odroczenie 2.4) to cel osobny od self-testów; zostaje w tym tickecie, bo ten sam skrypt i decyzja Ticket Leada.
- Render skilla: pierwszy `render_skill.py` dał `[WinError 5]` przy publish rename; powtórzony przez `tools/render-skill-retry.py` (AGENTS.md).
- Decyzje `(auto)`: w Design Notes (miejsce kroku, host runnera, limit, obie edycje w DW-217, `-OutputDir` zamiast zmiany konsoli runnera, brak przypadku w `check-checks-module.ps1`).