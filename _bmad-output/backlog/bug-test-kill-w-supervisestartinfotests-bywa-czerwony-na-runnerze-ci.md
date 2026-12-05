---
id: 35
type: bug
title: "Test `SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` bywa czerwony na runnerze CI"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
severity: P2
tracker_id: "MED-91"
remote: "nimbalyst://MED-91"
tracker_status: backlog
---

# Test `SuperviseStartInfoTests.Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` bywa czerwony na runnerze CI

## Description

Ten sam commit dał raz zieloną, raz czerwoną bramkę: test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive` ma wyścig. Czerwona bramka `release` zatrzymuje wydanie, a ponowny bieg nie daje pewności. Po poprawce test nie zależy od czasu ani od szybkości runnera. Ticket zmienia tylko test, nie `Kill` (`SuperviseMode.ProcessChild`, `process.Kill(entireProcessTree: false)`), chyba że builder znajdzie w nim prawdziwy błąd: wtedy opisuje go w osobnym nowym tickecie (Open), nie buduje go tutaj.

## Reproduction

1. Dowód z CI: commit `dfeb442987e05f353208b00b47f2f64f1c64f8b4`. Workflow `ci.yml`, bieg 47514805056: zielony. Workflow `release`, bieg 47517111873: czerwony, krok „Run the gate”, `dotnet-test` 6161 z 6162 testów zielone.
2. Czerwony test: `tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs:46`, `Process.GetProcessById(grandchildId)` po `Kill`: proces wnuka (`ping`) już nie istnieje.
3. Actual: ten sam commit raz zielony, raz czerwony, więc przyczyną jest wyścig w teście, nie zmiana kodu. Expected: zielony na każdej maszynie i pod obciążeniem CPU.
4. Test zmienił ostatnio ticket 11.12 (limit gotowości 120 s, AD-17).

## Cause Hypothesis

Hipoteza, builder potwierdza ją pomiarem przed zmianą. Test uruchamia `cmd.exe /c ping -n 60 127.0.0.1 > nul` i szuka „wnuka” przez `FindChildOf(shell.Id)`: zapytanie WMI `ParentProcessId = <shell>`, które zwraca **pierwszy** wiersz. Pod `cmd.exe` mogą żyć co najmniej dwa procesy: `ping.exe` i `conhost.exe` (host konsoli, który `cmd.exe` dostaje, gdy test startuje go bez okna). Kolejność wierszy WMI nie jest ustalona, a pętla kończy się na pierwszym wierszu. Gdy to `conhost.exe`, zabicie `cmd.exe` kończy też konsolę, `conhost.exe` znika po krótkiej chwili, a `GetProcessById` (linia 46) rzuca `ArgumentException` albo `HasExited` jest prawdą. Gdy `conhost.exe` zdąży zniknąć przed sprawdzeniem, test jest czerwony; gdy nie, zielony. Zależy to od szybkości runnera. Druga możliwość: pętla znajduje wnuka, zanim `ping` zdąży ruszyć. Test nie sprawdza nazwy znalezionego procesu.

## Acceptance Criteria

1. **Test jest deterministyczny**
   **Given** test `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive`
   **When** biegnie 20 razy z rzędu lokalnie oraz pod obciążeniem CPU (patrz `verify`)
   **Then** wszystkie biegi są zielone, a test nie zależy od krótkiego stałego opóźnienia ani od szybkości maszyny
2. **Test wybiera właściwego wnuka i sprawdza stan**
   **Given** proces dziecka (powłoka) z długo żyjącym procesem pod spodem, który nie kończy się sam (na przykład `ping -n 600` albo oczekiwanie na sygnał)
   **When** test wybiera wnuka po nazwie procesu, nie jako pierwszy wiersz zapytania, i po `Kill` dziecka sprawdza jego stan
   **Then** asercja dotyczy tego wnuka: żyje po `Kill`, a proces dziecka jest zakończony; test nie pada, gdy pod dzieckiem żyje także `conhost.exe` albo inny proces pomocniczy
3. **Test dowodzi poprawki**
   **Given** zmieniony test
   **When** uruchamiamy go na starym wyborze wnuka z atrapą, która wymusza wolną ścieżkę (na przykład podstawiony „pierwszy wiersz” będący procesem, który kończy się razem z dzieckiem)
   **Then** na starej logice test pada na asercji (nie na błędzie kompilacji); gdy stanu „przed” nie da się odtworzyć, plan zapisuje powód i dowód zastępczy
4. **Brak zmian w `src/`**
   **Given** diff ticketu
   **When** go przeglądamy
   **Then** nie ma w nim zmiany w `src/`; zachowanie `Kill` jest bez zmian; test sprząta swoje procesy (`ping`, powłoka) także po czerwonym przebiegu
5. **Bramka przechodzi**
   **Given** gałąź ticketu
   **When** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegnie raz
   **Then** wynik to `GATE PASS`
6. **Wpis w `deferred-work.md` opisuje przyczynę**
   **Given** `_bmad-output/initiative-mediastation-mvp/deferred-work.md`
   **When** ticket jest gotowy
   **Then** jest wpis z znacznikiem `DW-NEW-backlog-35-<k>` (Backlog Lead nadaje numer przy merge): przyczyna, dowód z CI i lista innych testów z tym samym wzorcem (`cmd /c ping` albo `ping` jako proces pomocniczy), a gdy takich nie ma, zdanie „brak”
7. **Lub: poprawka nie jest potrzebna, z dowodem**
   **Given** reprodukcja
   **When** pomiar pokazuje, że test jest zielony w 20 biegach pod obciążeniem i przyczyna nie istnieje
   **Then** dowód jest w Notes i zastępuje 1–6

## Verification

- `verify`: na bieżącej maszynie (zapisz jej nazwę w planie) pętla PowerShell `1..20 | ForEach-Object { dotnet test tests/MediaStation.App.Tests --no-build --filter "FullyQualifiedName~SuperviseStartInfoTests.Kill_ends_the_process_of_the_child" }` (po jednym `dotnet build`; to filtr jednego testu, bez aplikacji, Edge i żywych sprawdzeń). Obciążenie CPU bez żywego sprawdzenia: równolegle uruchom N procesów PowerShell z pętlą `while ($true) { }` (N = liczba rdzeni logicznych), powtórz 20 biegów, potem zatrzymaj procesy. Czerwona asercja przed poprawką: atrapa wyboru wnuka (patrz kryterium 3), nie błąd kompilacji; jeśli test potrzebuje nowego typu, plan wskazuje minimalny zalążek typu na bazie (`bmad-agent-po`, fakty sesji). Raz `dotnet test --filter "Category!=Desktop"` oraz bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, `GATE PASS`.
- Żywe punkty planu: `not-applicable`, powód `live checks off`.

## References

- parent — brak (backlog)
- ci — workflow `ci.yml` bieg 47514805056 (zielony) i workflow `release` bieg 47517111873 (czerwony, krok „Run the gate”), commit `dfeb442987e05f353208b00b47f2f64f1c64f8b4`
- test — tests/MediaStation.App.Tests/SuperviseStartInfoTests.cs, `Kill_ends_the_process_of_the_child_and_leaves_the_processes_under_it_alive`, `FindChildOf`
- code — src/MediaStation.App/Supervise/SuperviseMode.cs, `ProcessChild.Kill` (bez zmian w tym tickecie)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-405, DW-414, DW-415, DW-420 (ta sama klasa: test zależny od czasu lub szybkości); poprawka backlog-32 w tests/MediaStation.Core.Tests/MoonlightHostTests.cs (pomocnik ograniczony czasem sztucznego zegara)
- ticket — 11.12 (limit gotowości 120 s, AD-17), ostatnia zmiana testu

## Notes

- Decision: ryzyko `low`: zmiana tylko w jednym teście, bez logiki produkcyjnej; błąd poprawki zostawia bramkę czasem czerwoną, ale nie ukrywa regresji produkcyjnej (2026-12-05 (auto)).
- Decision: `severity: P2`, bez pierwszeństwa nad innymi biletami, ale przed następnym wydaniem, bo czerwona bramka `release` zatrzymuje je (2026-12-05 (auto), polecenie Program Lead).
- Decision: `hitl: false`; punkty na UM760 `not-applicable`, powód `live checks off` (2026-12-05 (auto)).
- Decision: test nie dostaje cechy `Category=Desktop`. Startuje prawdziwe procesy (`cmd.exe`, `ping.exe`), ale z `CreateNoWindow = true`, bez okna, bez pierwszego planu i bez klawiatury, więc `DesktopTraitGuardTests` go nie wymaga. Bieg w bramce `Category!=Desktop` jest tu właściwy, bo to właśnie bramka go uruchamia. Builder sprawdza to testem strażnika po zmianie (2026-12-05 (auto)).
- Decision: zakres to ten jeden test i jego pomocnik `FindChildOf`. Inne testy z `ping` pod `cmd` lub z `ping` jako procesem testowym (`Win32ProcessIdentityTests.A_child_process_is_identified_while_it_lives_and_gone_after_it_ends`, `VersionFolderStoreTests.A_real_process_that_runs_from_a_version_folder_makes_that_folder_busy_and_the_others_not`) nie szukają wnuka po kolejności wierszy, więc nie mają tej przyczyny; builder je tylko wymienia w wpisie DW (2026-12-05 (auto)).
- Decision: `Kill` bez zmian. Gdy builder znajdzie w nim prawdziwy błąd, zapisuje go jako `process`/follow-up w Open handoffu, nie buduje go tu (2026-12-05 (auto)).
- Assumption: przyczyną jest wybór pierwszego wiersza WMI, który bywa `conhost.exe`; builder potwierdza to pomiarem (lista dzieci `cmd.exe` w teście, kilka biegów) przed zmianą (2026-12-05 (auto)).
