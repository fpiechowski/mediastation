---
title: 'Test Kill w SuperviseStartInfoTests wybiera wnuka po nazwie i sprawdza jego stan'
type: bugfix
ticket: '35'
created: '2026-12-05'
status: built
baseline_revision: 'fec80303b0dd6ad7917f867e80e69bc59b87d37a'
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

**Problem:** Test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` bierze za wnuka pierwszy wiersz WMI pod `cmd.exe`. Ten wiersz to zawsze `conhost.exe` (pomiar: 40 z 40). Gdy `Kill` przychodzi, zanim `cmd.exe` uruchomi `ping`, konsola nie ma już procesów, `conhost.exe` kończy się i test pada (pomiar pod obciążeniem: 2 z 20). Ten sam commit daje raz zieloną, raz czerwoną bramkę `release`.

**Approach:** Test czeka na proces `PING.EXE` pod powłoką (wybór po nazwie obrazu, nie po kolejności wierszy), sprawdza, że żyje przed `Kill`, i po `Kill` sprawdza stan tego samego procesu przez trzymany uchwyt. `ping -n 600` nie kończy się sam w czasie testu. Kod `src/` zostaje bez zmian.

## Boundaries & Constraints

**Always:**
- Zmiany tylko w `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` i `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (oraz w tym planie).
- Nazwa testu zostaje ta sama (cytują ją `tools/coverage-map.json` i DW-344).
- Test sprząta swoje procesy (`ping`, powłoka, a przez nie `conhost`) także po czerwonym przebiegu i gdy `ping` nie zostanie znaleziony.
- Czekanie na `ping` to pętla z limitem czasu (Stopwatch, krok 100 ms), nie stałe opóźnienie.
- Każde polecenie `dotnet test` ma filtr `Category!=Desktop`.

**Never:**
- Zmiana `SuperviseMode.ProcessChild.Kill` ani innego pliku w `src/`. Prawdziwy błąd w `Kill` idzie do Open handoffu jako nowy ticket.
- Cecha `[Trait("Category", "Desktop")]` na klasie lub metodzie: test nie ma okna, wejścia ani pierwszego planu (`CreateNoWindow = true`).
- Uruchomienie aplikacji, Edge, żywego checku `tools/check-*` albo czegokolwiek na koncie Netflix.
- Zmiana innych testów z `ping` (`Win32ProcessIdentityTests`, `VersionFolderStoreTests`, `SupervisorHandoffPlatformTests`).
- Nowe pliki w `tools/`; skrypty pomocnicze pętli i obciążenia leżą tylko w `%TEMP%\mediastation-briefs\backlog-35-measure\`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wiersze `conhost` przed `ping` | wiersze `conhost.exe:10`, `PING.EXE:20` | wybór `20` | brak błędu |
| Wiersze `ping` przed `conhost` | wiersze `PING.EXE:20`, `conhost.exe:10` | wybór `20` | brak błędu |
| `ping` jeszcze nie ruszył | tylko wiersz `conhost.exe:10` | wybór `0`, pętla czeka dalej | brak błędu |
| Brak dzieci | brak wierszy | wybór `0` | brak błędu |
| Nazwa innej wielkości liter | wiersz `ping.exe:20` | wybór `20` (porównanie bez wielkości liter) | brak błędu |
| `ping` nie pojawia się w limicie | powłoka bez `PING.EXE` przez 30 s | asercja `NotEqual(0, …)` z listą widzianych wierszy w komunikacie | `finally` zabija drzewo powłoki |
| Obciążenie CPU | 2 × liczba rdzeni logicznych pętli `while ($true) { }` | test zielony 20 z 20 | brak błędu |

</intent-contract>

## Code Map

- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs:21-64` -- test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive`: start powłoki (linia 24, `ping -n 60`), pętla 100 × 100 ms (linie 32-39), `Kill` (43), `GetProcessById` po `Kill` (46, miejsce czerwieni w CI), `finally` sprząta tylko wnuka (49-63; powłoka bez sprzątania, gdy wnuk nie znaleziony).
- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs:66-79` -- `FindChildOf`: `SELECT ProcessId … WHERE ParentProcessId = {parentId}`, zwraca pierwszy wiersz. To przyczyna. Do zastąpienia zapytaniem o `ProcessId, Name` i czystym wyborem po nazwie.
- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs:81-100` -- dwa inne testy klasy (`CreateStartInfo`); bez zmian.
- `src/MediaStation.App/Supervise/SuperviseMode.cs:89-103` -- `ProcessChild`, `Kill() => process.Kill(entireProcessTree: false)`. Tylko odczyt. Pomiar pokazał, że `ping` żyje po `Kill` (10 z 10), więc `Kill` działa zgodnie z projektem (ticket 11.12).
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- ma już `System.Management` 10.0.14 i `xunit.v3` (`TestContext.Current.CancellationToken`); bez zmian.
- `tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs:23-41` -- lista API pulpitu (AD-20). Nowy kod nie używa żadnego z nich; strażnik biegnie w `dotnet test --filter "Category!=Desktop"` i ma zostać zielony.
- `global.json` -- runner `Microsoft.Testing.Platform`: pojedynczy projekt uruchamia `dotnet test --project <ścieżka>`, nie `dotnet test <ścieżka>`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md:3797-3805` -- DW-344: ten sam błąd, zapisany 2026-11-27 (UM760). Ostatni wpis pliku to DW-442 (linia 4772); nowy wpis idzie na koniec pliku.
- Inne testy z `ping` (tylko do listy we wpisie DW, bez zmian): `Win32ProcessIdentityTests.cs:25` (`cmd /c ping`, ale sprawdza samo dziecko `cmd.exe`, nie wnuka), `VersionFolderStoreTests.cs:325` (kopia `PING.EXE` startowana wprost), `SupervisorHandoffPlatformTests.cs:286` (`PING.EXE` wprost, bez `cmd.exe`). Żaden nie wybiera procesu po kolejności wierszy WMI.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/backlog/bug-test-kill-w-supervisestartinfotests-bywa-czerwony-na-runnerze-ci-plan.md` (Implementation Notes; pomiar „przed”, bez zmian kodu) -- na bazie `fec8030` zbuduj raz i uruchom pętlę 20 biegów pod obciążeniem (polecenie 3 w `## Verification`); zapisz liczbę czerwonych biegów i ścieżkę logu w Implementation Notes -- stan „przed” jako dowód; 0 czerwonych nie blokuje, bo pomiar `race.ps1` (Design Notes) już pokazał 2 z 20.
- [x] `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` -- (a) zastąp `FindChildOf` metodą `ChildrenOf(int parentId)`, która zwraca listę `(int Id, string Name)` z `SELECT ProcessId, Name FROM Win32_Process WHERE ParentProcessId = {parentId}` (każdy `ManagementObject` w `using`), i czystą metodą `internal static int PickChildNamed(IEnumerable<(int Id, string Name)> rows, string image)` (porównanie `StringComparison.OrdinalIgnoreCase`, `0` gdy brak); (b) w teście: powłoka `cmd.exe /c ping -n 600 127.0.0.1 > nul`; pętla do 30 s (Stopwatch, `Task.Delay(100, TestContext.Current.CancellationToken)`) aż `PickChildNamed(ChildrenOf(shell.Id), "PING.EXE") != 0`; `Assert.NotEqual(0, …)` z komunikatem, który podaje ostatnio widziane wiersze; otwórz `Process.GetProcessById` wnuka przed `Kill` i trzymaj ten uchwyt; sprawdź `Assert.Equal("PING", grandchild.ProcessName, ignoreCase: true)` i `Assert.False(grandchild.HasExited)` przed `Kill`; `new SuperviseMode.ProcessChild(shell).Kill()`; `Assert.True(shell.WaitForExit(10_000))`; `grandchild.Refresh()`; `Assert.False(grandchild.HasExited)`; (c) `finally`: zabij wnuka przez trzymany uchwyt, gdy żyje; gdy powłoka nie skończyła się, `shell.Kill(entireProcessTree: true)`; złap `InvalidOperationException` i `ArgumentException` (proces już skończony); (d) dodaj `[Theory]` `The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows` z przypadkami pięciu pierwszych wierszy macierzy I/O; (e) zaktualizuj komentarz `<summary>` testu: wybór po nazwie, bo pod powłoką żyje też `conhost.exe` (DW-344, backlog-35) -- poprawka przyczyny i dowód niezależny od kolejności wierszy.
- [x] `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` (zmiana tymczasowa, wynik w Implementation Notes planu; dowód „stara logika pada”) -- podmień ciało `PickChildNamed` na stary wybór pierwszego wiersza (`rows.Select(r => r.Id).FirstOrDefault()`), uruchom polecenie 4, zapisz nazwy czerwonych testów i komunikaty asercji, cofnij zmianę i sprawdź `git diff`, że ciało jest znów nowe -- kryterium 3 ticketu.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- (a) na końcu pliku dodaj wpis `### DW-NEW-backlog-35-1: …` w formacie wpisów DW-440..DW-442 (`origin`, `location`, `source_spec`, `severity`, `reason`, `owner`, `status`, `resolution`): przyczyna (pierwszy wiersz WMI to `conhost.exe`; `Kill` przed startem `ping` kończy konsolę), dowód z CI (commit `dfeb442987e05f353208b00b47f2f64f1c64f8b4`, `ci.yml` 47514805056 zielony, `release` 47517111873 czerwony, `dotnet-test` 6161 z 6162), pomiar z ALDER (Design Notes), lista testów z tym samym wzorcem: „brak” z trzema testami z Code Map i powodem; `status: done 2026-12-05`, `resolution: backlog-35`; (b) do DW-344 dopisz linię `Update 2026-12-05 (auto), Dev backlog-35, ran on ALDER (B760 Pro RS/D4, Windows 11 Home): …` (inna maszyna z polecenia w AGENTS.md, „Current machine”, zastępuje ALDER) z odnośnikiem do `DW-NEW-backlog-35-1` i zmień jego `status: open` na `status: done 2026-12-05` -- kryterium 6 ticketu i zamknięcie starego wpisu tego samego błędu.
- [x] `_bmad-output/backlog/bug-test-kill-w-supervisestartinfotests-bywa-czerwony-na-runnerze-ci-plan.md` (Implementation Notes; pomiary „po”) -- uruchom polecenia 1-3 i 5-7 z `## Verification` po kolei; każde z poleceniem, kodem wyjścia, commitem i ścieżką logu w Implementation Notes -- kryteria 1, 4, 5 ticketu.

**Acceptance Criteria:**
- Given gałąź ticketu po jednym `dotnet build`, when pętla 20 biegów testu `Kill_ends_the_process_of_the_child…` biegnie bez obciążenia, then wszystkie 20 biegów mają kod wyjścia 0, a log podaje `RED=0`.
- Given 2 × liczba rdzeni logicznych procesów `pwsh` z pętlą `while ($true) { }`, when ta sama pętla 20 biegów biegnie pod tym obciążeniem, then log podaje `RED=0`, a po biegu nie żyje żaden proces `PING` ani `pwsh` obciążenia uruchomiony w tym pomiarze.
- Given tymczasowy stary wybór pierwszego wiersza w `PickChildNamed`, when biegnie polecenie 4, then co najmniej `The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows` (przypadek `conhost` przed `ping`) i test `Kill_ends…` (asercja nazwy `PING`) są czerwone na asercji, nie na błędzie kompilacji.
- Given diff gałęzi względem `fec80303b0dd6ad7917f867e80e69bc59b87d37a`, when `git diff --stat fec80303b0dd6ad7917f867e80e69bc59b87d37a -- src/` biegnie, then wynik jest pusty, a `git diff --name-only` podaje tylko plik testu, `deferred-work.md` i pliki ticketu 35.
- Given gałąź ticketu, when `dotnet test MediaStation.slnx --filter "Category!=Desktop"` biegnie raz, then kod wyjścia to 0, a w wyniku jest zielony `DesktopTraitGuardTests` (klasa `SuperviseStartInfoTests` nie potrzebuje cechy `Desktop`).
- Given gałąź ticketu, when `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-35` biegnie raz, then ostatnia linia wyniku to `GATE PASS`.
- Given `deferred-work.md`, when szukamy `DW-NEW-backlog-35-1`, then wpis podaje przyczynę, dowód z CI, pomiar z ALDER i listę „brak” z trzema testami z `ping`, a DW-344 ma `status: done 2026-12-05` i linię `Update` z odnośnikiem do niego.

## Implementation Notes

Dev backlog-35, 2026-12-05, ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, Windows 11 Home). Baza `fec80303b0dd6ad7917f867e80e69bc59b87d37a` jest przodkiem `HEAD` (`git merge-base --is-ancestor`, kod 0). Wszystkie polecenia biegły z katalogu worktree, na `fec8030` z niezacommitowanymi zmianami tego etapu (commit etapu: SHA w handoffie). Logi leżą w `%TEMP%\mediastation-briefs\`; skrypt pętli to `backlog-35-measure\loop.ps1` (`-Factor 0` bez obciążenia, `-Factor 2` = 2 × liczba rdzeni logicznych = 40 procesów `pwsh` z `while ($true) { }`).

**Zmiany.**
- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs`: `FindChildOf` zastąpione przez `ChildrenOf` (wiersze `ProcessId, Name`) i czyste `PickChildNamed` (`OrdinalIgnoreCase`, `0` gdy brak). Test startuje `cmd.exe /c ping -n 600 127.0.0.1 > nul`, czeka do 30 s (Stopwatch, krok 100 ms) na `PING.EXE`, otwiera ten proces i przed `Kill` sprawdza nazwę `PING` i `HasExited == false`; po `Kill` i `shell.WaitForExit(10_000)` robi `Refresh()` i sprawdza `HasExited == false` na tym samym uchwycie. `finally` zabija `ping` (własny uchwyt) i drzewo powłoki (`KillIfAlive`, łapie `InvalidOperationException` i `ArgumentException`). Nowy `[Theory]` `The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows` (5 przypadków macierzy). Komentarz `<summary>` zaktualizowany. Nazwa testu bez zmian. Bez cechy `Desktop`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: nowy wpis `DW-NEW-backlog-35-1` na końcu (`status: done 2026-12-05`, `resolution: backlog-35`); DW-344 ma `status: done 2026-12-05` i linię `Update` z odnośnikiem do niego (`ran on ALDER`, maszyna zidentyfikowana na początku sesji).
- `src/` bez zmian.

**Decyzje (auto).**
- Asercja „nie znaleziono” to `Assert.True(grandchildId != 0, komunikat)`, nie `Assert.NotEqual(0, …)`: `Assert.NotEqual` w xUnit v3 nie ma parametru komunikatu, a plan chce w komunikacie ostatnio widzianych wierszy (2026-12-05 (auto)).
- Plik testu zapisany z końcami linii LF; git (`core.autocrlf`) zamieni je na CRLF w kopii roboczej przy następnym dotknięciu. To tylko ostrzeżenie (2026-12-05 (auto)).

**Zapis poleceń z `## Verification`** (polecenie, kod wyjścia, commit, log):
1. `dotnet build tests/MediaStation.App.Tests -nologo`: kod 0, `fec8030` + zmiany, `backlog-35-dev-build-1.log` (bez ostrzeżenia z `SuperviseStartInfoTests.cs`; ostrzeżenia z innych plików są wcześniejsze).
2. Pętla 20 biegów bez obciążenia (`loop.ps1 -Runs 20 -Factor 0`, filtr `FullyQualifiedName~SuperviseStartInfoTests.Kill_ends_the_process_of_the_child&Category!=Desktop`): 20 z 20 kod 0, `PING left: 0`, `RED=0`; `fec8030` + zmiany; `backlog-35-dev-after-noload.log`.
3. Ta sama pętla pod obciążeniem (`-Factor 2`, 40 procesów): 20 z 20 kod 0, `PING left: 0`, obciążenie zatrzymane, `RED=0`; `fec8030` + zmiany; `backlog-35-dev-after-load.log`. Stan „przed” (ta sama pętla na `fec8030` bez zmian kodu): `RED=0`, `backlog-35-dev-before-load.log`; to nie blokuje (zadanie 1 planu), bo `race.ps1` ze starą logiką dał 2 z 20 (Design Notes), a 20 zielonych biegów starej logiki zdarza się z szansą ok. 12 % przy tym współczynniku. Dlatego dowodem poprawki jest też punkt 4.
4. Dowód starej logiki: tymczasowe ciało `PickChildNamed` = `rows.Select(r => r.Id).FirstOrDefault()`, `dotnet build` kod 0 (`backlog-35-dev-build-old.log`), `dotnet test --project tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~SuperviseStartInfoTests&Category!=Desktop"`: kod 2, 3 z 8 czerwone, `backlog-35-dev-test-old-logic.log`. Czerwone, wszystkie na asercji: `The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows(rows: "conhost.exe:10,PING.EXE:20", expected: 20)` (`Assert.Equal`, oczekiwano 20, jest 10), ten sam `[Theory]` `(rows: "conhost.exe:10", expected: 0)` (oczekiwano 0, jest 10) i `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` (`Assert.Equal`, oczekiwano `"PING"`, jest `"conhost"`). Zmiana cofnięta (plik równy zapisanej nowej wersji, `PickChildNamed` znowu ma `rows.Where(...)`), potem `dotnet build` kod 0 (`backlog-35-dev-build-2.log`).
5. `git diff --stat fec80303b0dd6ad7917f867e80e69bc59b87d37a -- src/`: pusty wynik. `git diff --name-only fec80303…`: `_bmad-output/initiative-mediastation-mvp/deferred-work.md`, `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs` (plik planu jest nieśledzony, więc `git diff` go nie podaje; po commicie etapu będzie w diffie). Kod 0.
6. `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz): kod 0, `total: 6167, failed: 0, succeeded: 6167, skipped: 0`; `fec8030` + zmiany; `backlog-35-dev-test-1.log`; czerwone testy: brak. `DesktopTraitGuardTests` zielony (`dotnet test --project tests/MediaStation.Core.Tests --no-build --filter "FullyQualifiedName~DesktopTraitGuardTests&Category!=Desktop"`: kod 0, 64 z 64).
7. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-35` (raz): ostatnia linia `GATE PASS`, kod 0; `fec8030` + zmiany; `backlog-35-merge-gate.log` (`dotnet-test` PASS 287,5 s).

**Audyt macierzy.** Wiersze 1-5: pięć przypadków `[Theory]` (biegły w pełnym biegu, `succeeded: 6167`; w biegu starej logiki dwa z nich padły, więc testują wybór). Wiersz 6 (`ping` nie pojawia się w 30 s): komunikat z listą wierszy i `finally` są w teście; bieg go nie wymusił (brak deterministycznego sposobu, Design Notes). Wiersz 7 (obciążenie CPU): pętla pod obciążeniem, 20 z 20.

**Żywe punkty:** `not-applicable`, powód `live checks off` / `verification stage off` (Bieg testu na UM760 i na runnerze CI `release`).

**Open (poza tym ticketem):** brak nowego ticketu; `Kill` w `src/` działa zgodnie z projektem (`ping` żyje po `Kill`).

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 16, false 3, maybe-false 2
- lenses: blind-hunter (11), edge-case-hunter (8), verification-gap (1, plan stale), intent-alignment (opis, 0 findings; rozbieżności powierzchni są opisane niżej jako uwagi, nie defekty)
- findings:
  - `[low]` `[reject]` Blind: `KillIfAlive` nie łapie `Win32Exception`, wyjątek w `finally` maskuje prawdziwą czerwień — proces własnego dziecka tego samego użytkownika nie rzuca odmowy dostępu w tym teście; poprawka dodaje gałęzie bez wykazanej drogi do błędu.
  - `[low]` `[reject]` Blind: błąd WMI lub `null` w `ChildrenOf` w pętli 30 s — `null` w `Name` jest obsłużony (`string.Equals`); przejściowy `ManagementException` nie został pokazany w 80 biegach; stary kod miał to samo zapytanie.
  - `[false]` `[reject]` Blind: pomiar „przed” nie odtwarza błędu, więc „po” niewiele dowodzi — fakt prawdziwy i zapisany w Implementation Notes (punkt 3); dowodem poprawki jest punkt 4 (stara logika pada na asercjach), więc nie jest to defekt zmiany.
  - `[low]` `[reject]` Blind: brak zapisu poleceń 5-7 w Implementation Notes — zapisane w Finalize (punkty 5-7 zapisu poleceń); naprawa to edycja planu, więc odrzucone jako uwaga do przeglądu.
  - `[low]` `[reject]` Blind: plan nieaktualny (`[ ]`, `Auto Run Result`, Code Map z numerami linii) — `[x]` i `Auto Run Result` poprawione w Finalize; numery linii Code Map opisują bazę.
  - `[false]` `[reject]` Blind: kontrakt (`Assert.NotEqual`) i kod (`Assert.True(..., komunikat)`) się rozchodzą bez zapisu — zapis jest w Implementation Notes, „Decyzje (auto)”.
  - `[low]` `[reject]` Blind: dowody w `%TEMP%` poza repozytorium — ścieżki wskazuje brief etapu; klucz liczb jest w DW i w planie.
  - `[false]` `[reject]` Blind: `DW-NEW-backlog-35-1` to znacznik zastępczy — tak każe brief i kryterium 6 (Backlog Lead nadaje numer przy merge).
  - `[low]` `[reject]` Blind: słaby `[Theory]`, brak przypadków z dwoma `PING.EXE`/pustą nazwą, `internal` zamiast `private` — plan wprost wskazuje pięć przypadków macierzy i `internal`; przypadki dodatkowe to rozszerzenie.
  - `[low]` `[reject]` Blind: mieszany język artefaktów — Implementation Notes przepisane po polsku w Finalize; linia o `eol` poprawiona.
  - `[low]` `[reject]` Blind: DW-344 nadal opisuje inną poprawkę w `reason`, a linia `Update` leży nad starszą — wpis jest zamknięty z odnośnikiem; porządek linii jest kosmetyczny.
  - `[low]` `[reject]` Edge: `KillIfAlive` nie łapie `Win32Exception`/`AggregateException` — jak wyżej.
  - `[low]` `[reject]` Edge: kolejne wywołania sprzątania nie są w osobnych `try`/`finally`, przy wyjątku pierwszego `ping -n 600` żyje ok. 10 min — jak wyżej; wymaga wyjątku nieobsłużonego typu, którego nie pokazano.
  - `[low]` `[reject]` Edge: pętla nie sprawdza `shell.HasExited`, więc przy wczesnym wyjściu powłoki czeka pełne 30 s — test i tak pada z komunikatem, tylko po 30 s; nie dotyczy zielonej ścieżki.
  - `[low]` `[reject]` Edge: `Process.GetProcessById` może rzucić `ArgumentException`, gdy `ping` skończy się między odczytem WMI a otwarciem — `ping -n 600` nie kończy się sam w czasie testu.
  - `[low]` `[reject]` Edge: pojedynczy błąd WMI pod obciążeniem — jak wyżej.
  - `[low]` `[reject]` Edge: brak przypadków dwóch `PING.EXE` i `null` w nazwie — jak wyżej.
  - `[maybe-false]` `[reject]` Edge: „40 z 40” w DW nie zgadza się z 10 + 20 + 20 w Design Notes — 40 to dwie serie `race.ps1` (wybór starej logiki); seria `measure.ps1` (10) liczy pierwszy wiersz osobno; wartość low, kosmetyka.
  - `[low]` `[reject]` Edge: `Auto Run Result` mówi `ready-for-dev`, zadania `[ ]` — poprawione w Finalize.
  - `[low]` `[reject]` Verification-gap: plan nieaktualny — jak wyżej. Brak luk weryfikacji: `[Theory]` + asercja nazwy `PING` + bieg starej logiki pokrywają zmianę.
  - `[maybe-false]` `[reject]` Intent-alignment, uwaga: zmiana mierzy się na ALDER, nie na runnerze CI, a „stara logika pada” pokazuje asercję nazwy, nie wyjątek z CI — to opisana rozbieżność powierzchni, nie defekt: plan (Design Notes) wybrał dowód z `[Theory]` i asercji nazwy, bo atrapa „wolnej ścieżki” nie jest deterministyczna; bieg na runnerze to `not-applicable` (`live checks off`) i następny `release`.

## Design Notes

Maszyna planu: ALDER (`ALDER`, płyta `B760 Pro RS/D4`, Windows 11 Home), 2026-12-05. Baza `fec80303b0dd6ad7917f867e80e69bc59b87d37a` jest przodkiem `HEAD` (`git merge-base --is-ancestor`, kod 0).

**Pomiar hipotezy (przed zmianą, bez aplikacji, Edge i żywych checków).** Skrypty w `%TEMP%\mediastation-briefs\backlog-35-measure\`:
- `measure.ps1` (10 biegów, `Get-CimInstance`): pod `cmd.exe` żyją zawsze 2 procesy, `conhost.exe` i `PING.EXE`; pierwszy wiersz to `conhost.exe` w 10 z 10; po `Kill(false)` powłoki i 500 ms oba procesy żyją w 10 z 10 (`conhost` żyje, dopóki `ping` jest podłączony do konsoli). Log: `%TEMP%\mediastation-briefs\backlog-35-plan-measure-1.log`.
- `race.ps1` (stara logika testu: `ManagementObjectSearcher`, pierwszy wiersz, `Kill` od razu), 20 biegów bez obciążenia: wybór `conhost.exe` 20 z 20, wiersze `conhost.exe,PING.EXE`, 0 czerwonych. Log: `backlog-35-plan-measure-2.log`.
- `with-load.ps1` + `race.ps1`, 40 procesów obciążenia (2 × 20 rdzeni logicznych), 20 biegów: wybór `conhost.exe` 20 z 20; w 17 biegach pierwszy odczyt widział tylko `conhost.exe` (`ping` jeszcze nie ruszył); 2 z 20 czerwone (wybrany `conhost.exe` nie żył po `Kill`). Log: `backlog-35-plan-measure-3.log`.

Wniosek: hipoteza Sofii jest prawdziwa w złożonej formie. Wybór pierwszego wiersza daje zawsze `conhost.exe`, a test jest czerwony tylko wtedy, gdy `Kill` przychodzi przed startem `ping` (obie możliwości z ticketu naraz). Wtedy konsola nie ma podłączonych procesów i `conhost.exe` kończy się. `Kill` w `src/` działa poprawnie: brak nowego ticketu.

**Sprawdzenie polecenia testu na bazie.** `dotnet build tests/MediaStation.App.Tests` (kod 0) i `dotnet test --project tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~SuperviseStartInfoTests.Kill_ends_the_process_of_the_child&Category!=Desktop"` (kod 0, 1 test zielony, 6,8 s). Log: `%TEMP%\mediastation-briefs\backlog-35-plan-test-1.log`. Brak czerwonych testów.

**Decyzje planu:**
- Polecenie `dotnet test` dla jednego projektu ma `--project`, bo `global.json` ustawia runner `Microsoft.Testing.Platform`; `verify` ticketu podaje formę bez `--project` (2026-12-05 (auto)).
- Obciążenie to 2 × liczba rdzeni logicznych, nie 1 ×: przy 2 × stara logika dała 2 z 20 czerwonych, więc ten poziom pokazuje wyścig; jest mocniejszy niż `verify` ticketu (2026-12-05 (auto)).
- Dowód „stara logika pada” to czysty `[Theory]` wyboru po wierszach plus asercja nazwy `PING` w teście z procesami. Atrapa „wolnej ścieżki” (zabicie powłoki przed startem `ping`) nie jest deterministyczna, a podmiana wyboru na pierwszy wiersz daje deterministyczną czerwień na asercji: `conhost.exe` był pierwszym wierszem w 40 z 40 biegów (2026-12-05 (auto)).
- DW-344 to ten sam błąd; dostaje `status: done 2026-12-05` i odnośnik do `DW-NEW-backlog-35-1`, a nowy wpis niesie przyczynę i dowód z CI, jak chce kryterium 6 (2026-12-05 (auto)).
- `ping -n 600` zamiast `-n 60`: `ping` nie kończy się sam w czasie testu ani pod obciążeniem (2026-12-05 (auto)).
- Test nie dostaje cechy `Desktop` (decyzja z Notes ticketu); potwierdza to zielony `DesktopTraitGuardTests` w pełnym biegu.

Szkic wyboru (wzór, nie gotowy kod):

```csharp
internal static int PickChildNamed(IEnumerable<(int Id, string Name)> rows, string image) =>
    rows.Where(r => string.Equals(r.Name, image, StringComparison.OrdinalIgnoreCase))
        .Select(r => r.Id)
        .FirstOrDefault();
```

## Verification

**Commands:** (każde polecenie z katalogu worktree; cały wynik każdego pełnego biegu testów do logu, ścieżka z briefu etapu)
1. `dotnet build tests/MediaStation.App.Tests -nologo` -- expected: kod 0.
2. Pętla 20 biegów bez obciążenia:
   `pwsh -NoProfile -Command '$red=0; 1..20 | ForEach-Object { dotnet test --project tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~SuperviseStartInfoTests.Kill_ends_the_process_of_the_child&Category!=Desktop"; if ($LASTEXITCODE -ne 0) { $red++ } }; "RED=$red"'` -- expected: `RED=0`.
3. Ta sama pętla pod obciążeniem: przed pętlą `$burn = 1..(2*[Environment]::ProcessorCount) | ForEach-Object { Start-Process pwsh -ArgumentList '-NoProfile','-Command','while ($true) { }' -WindowStyle Hidden -PassThru }`, pętla w `try`, w `finally` `$burn | Stop-Process -Force`; po biegu `Get-Process -Name PING -ErrorAction SilentlyContinue | Where-Object StartTime -ge $start` jest puste (`$start = Get-Date` przed pętlą) -- expected: `RED=0` i brak procesów `PING` z pomiaru. (Gotowy wzór: `%TEMP%\mediastation-briefs\backlog-35-measure\with-load.ps1`.)
4. Dowód starej logiki (tylko z tymczasową podmianą `PickChildNamed`, po `dotnet build`): `dotnet test --project tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~SuperviseStartInfoTests&Category!=Desktop"` -- expected: kod różny od 0, czerwone `The_grandchild_is_picked_by_its_image_name_whatever_the_order_of_the_rows` (przypadek `conhost` przed `ping`) i `Kill_ends…` na asercji nazwy; po cofnięciu podmiany polecenie 1 i ten bieg dają kod 0.
5. `git diff --stat fec80303b0dd6ad7917f867e80e69bc59b87d37a -- src/` -- expected: pusty wynik; `git diff --name-only fec80303b0dd6ad7917f867e80e69bc59b87d37a` -- expected: tylko `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i pliki ticketu 35.
6. `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (raz) -- expected: kod 0, `DesktopTraitGuardTests` zielony.
7. `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-35` (raz) -- expected: `GATE PASS`.

**Live (not-applicable: live checks off):**
- Bieg testu na UM760 i na runnerze CI (`release`) -- not-applicable, powód `live checks off`; najmocniejszy dowód to polecenia 2-3 na bieżącej maszynie i bramka (polecenie 7). Brak innych żywych punktów: test nie potrzebuje aplikacji, okna ani Edge.

## Auto Run Result

Status: built. Maszyna: ALDER. Dev backlog-35, 2026-12-05.

**Zmiana.** Test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` wybiera wnuka po nazwie obrazu (`PING.EXE`) zamiast pierwszego wiersza WMI (zawsze `conhost.exe`), czeka na niego w pętli z limitem 30 s, sprawdza, że żyje przed `Kill`, po `Kill` sprawdza stan tego samego procesu przez trzymany uchwyt i sprząta swoje procesy. `ping -n 600`. Nowy `[Theory]` pinuje wybór po nazwie w obu kolejnościach wierszy. `src/` bez zmian.

**Pliki.**
- `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs`: poprawka przyczyny i `[Theory]`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: `DW-NEW-backlog-35-1` (done) i zamknięcie DW-344 z odnośnikiem.
- ten plan.

**Przegląd (thorough, 4 soczewki).** 21 uwag: patche 0, odroczone 0, odrzucone 21 (16 low, 3 false, 2 maybe-false), każda z powodem w `## Review Triage Log`. Odrzucone uwagi o nieaktualnym planie i braku zapisu poleceń 5-7 zostały i tak załatwione w Finalize (zadania `[x]`, zapis poleceń, ten blok).

**Weryfikacja.** Polecenia 1-7 z `## Verification` z kodami wyjścia i logami są w `## Implementation Notes`: pętle 20 z 20 zielone bez obciążenia i pod obciążeniem, stara logika czerwona na asercjach (3 z 8), `src/` bez diffu, `dotnet test MediaStation.slnx --filter "Category!=Desktop"` 6167 z 6167, `GATE PASS`. Punkty żywe `not-applicable` (`live checks off`, `verification stage off`).

**Follow-up review recommended:** `false` (0 patchy).

**Ryzyka resztkowe.** (1) Stan „przed” (20 biegów starej logiki pod obciążeniem) dał 0 czerwonych; dowodem poprawki jest deterministyczna czerwień starej logiki na asercjach, nie odtworzenie czerwieni z CI. (2) Test nie był uruchomiony na runnerze CI; zobaczy go następny `release`. (3) Ścieżka „`ping` nie pojawił się w 30 s” nie jest wymuszona w biegu.
