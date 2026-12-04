---
id: 32
type: bug
title: "Testy `MoonlightHostTests` bywają czerwone na runnerze CI: `Rig.AdvanceUntil` ma 10 s deadline zegarowy (DW-420)"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P1
tracker_id: "MED-88"
remote: "nimbalyst://MED-88"
tracker_status: backlog
---

# Testy `MoonlightHostTests` bywają czerwone na runnerze CI: `Rig.AdvanceUntil` ma 10 s deadline zegarowy (DW-420)

## Description

Bramka `ci.yml` na `master` jest czerwona: dwa testy `MoonlightHostTests` padają na runnerze GitHub, a lokalnie przechodzą. Czerwona bramka blokuje wydanie `v0.3.0`. Pomocnik testów `Rig.AdvanceUntil` ma limit 10 s czasu zegarowego (`Wait`), a przesuwa zegar testu o 100 ms na krok i po każdym kroku czeka krótko w czasie rzeczywistym. Długie odcinki czasu testowego (40 s przy teście „root survives the kill”) zależą więc od szybkości maszyny. Po poprawce testy `MoonlightHostTests` nie zależą od szybkości runnera. Ticket zmienia tylko testy, nie logikę produkcyjną.

## Reproduction

1. Dowód z CI: `ci.yml` dla commitu `0775b4157f0b14b1f5088de8ee7b295b7246d2d0`, bieg https://github.com/fpiechowski/mediastation/actions/runs/47373998021, job `gate`, krok „Run the gate”: `FAIL dotnet-test` (6082 z 6084 testów zielone).
2. Czerwone testy: `MoonlightHostTests.A_root_that_survives_the_kill_logs_a_warning_after_forty_seconds` i `MoonlightHostTests.A_stream_window_that_cannot_be_picked_is_classified_as_a_window_attach_failure`. Oba kończą się `Assert.Fail "The condition did not hold"` w `Rig.AdvanceUntil` (`tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, około linii 2514): limit 10 s czasu zegarowego minął, gdy zegar testu jeszcze się przesuwał.
3. Actual: oba testy czerwone na runnerze CI. Expected: zielone na każdej maszynie, także pod obciążeniem CPU.
4. Lokalnie na ALDER oba testy w izolacji przechodzą (2 z 2). Plik `MoonlightHostTests.cs` zmienił ostatnio backlog-30 (MED-43).

## Cause Hypothesis

`Rig.AdvanceUntil` łączy dwa zegary: sztuczny `FakeTimeProvider` (krok 100 ms) i limit rzeczywisty `DateTime.UtcNow + Wait` (10 s). Każdy krok czeka `Task.Delay(2)` w czasie rzeczywistym. Test „root survives the kill” potrzebuje 40 s czasu testowego, czyli ponad 400 kroków. Na maszynie o wolnym timerze lub pod obciążeniem (runner CI, bieg równoległy bramki) 400 kroków trwa dłużej niż 10 s. Drugi test ma ten sam kształt: `AdvanceUntil(() => rig.Posted.Count >= 1)` czeka na upływ czasu testowego okna. Ten sam wzorzec ma 21 miejsc z DW-420 i testy z DW-405, DW-414 i DW-415. To jest hipoteza: builder ją potwierdza pomiarem (liczba kroków i czas zegarowy na teście) przed zmianą.

## Acceptance Criteria

1. **Testy `MoonlightHostTests` nie zależą od szybkości maszyny**
   **Given** dwa czerwone testy z reprodukcji i cała klasa `MoonlightHostTests`
   **When** klasa biegnie lokalnie oraz pod obciążeniem CPU (patrz `verify`)
   **Then** wszystkie testy są zielone, a żaden warunek zakończenia pętli przesuwania zegara nie zależy od limitu czasu zegarowego krótszego niż czas testowy, który ma upłynąć
2. **Wspólny pomocnik pokrywa jak najwięcej miejsc z DW-420**
   **Given** pomocniki `Rig.AdvanceUntil` i `Rig.AdvanceFor` (gdzie mają tę samą przyczynę)
   **When** poprawka zmienia pomocnik, a nie każde miejsce z osobna
   **Then** wszystkie 21 miejsc z DW-420 korzysta z poprawionego pomocnika, a miejsca, które potrzebują jeszcze `WaitLog("moonlightQuit")` przed przesunięciem zegara (kształt DW-405 i DW-414), dostają je z komentarzem, bez luzowania asercji czasu
3. **Testy dowodzą poprawki**
   **Given** poprawiony pomocnik
   **When** test używa atrapy wymuszającej wolną ścieżkę (np. opóźnienie zegarowe każdego kroku większe niż dawny limit podzielony przez liczbę kroków)
   **Then** nowy lub zmieniony test pada na asercji (nie na błędzie kompilacji) na kodzie sprzed poprawki i przechodzi po poprawce; gdy stanu „przed” nie da się odtworzyć, plan zapisuje powód i dowód zastępczy
4. **Brak zmian w `src/`**
   **Given** diff ticketu
   **When** go przeglądamy
   **Then** nie ma w nim zmiany w `src/` ani w testach innych klas niż te, które współdzielą pomocnik
5. **Bramka przechodzi**
   **Given** gałąź ticketu
   **When** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegnie raz
   **Then** wynik to `GATE PASS`
6. **Wpis DW-420 jest zamknięty albo zawężony**
   **Given** wpis DW-420 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`
   **When** ticket jest gotowy
   **Then** wpis ma `status: done` z datą, albo jest zawężony z powodem i listą miejsc, które zostają; nowy wpis DW z budowy ma znacznik `DW-NEW-backlog-32-<k>`
7. **Lub: poprawka nie jest potrzebna, z dowodem**
   **Given** reprodukcja
   **When** pomiar pokazuje, że testy są zielone pod obciążeniem i na runnerze CI
   **Then** dowód jest w Notes i zastępuje 1–6

## Verification

- `verify`: na bieżącej maszynie (zapisz jej nazwę w planie) `dotnet test --filter "FullyQualifiedName~MoonlightHostTests&Category!=Desktop"`, potem raz `dotnet test --filter "Category!=Desktop"` (całość, jeden raz). Obciążenie bez uruchamiania aplikacji, Edge ani żywego sprawdzenia: równolegle do biegu klasy uruchom N procesów PowerShell z pętlą `while ($true) { }` (N = liczba rdzeni logicznych), uruchom klasę 3 razy, potem zatrzymaj procesy. Alternatywa: `dotnet test -- xunit.parallelizeTestCollections=true` jak w bramce. Czerwona asercja przed poprawką: atrapa lub wstrzyknięte opóźnienie kroku, nie błąd kompilacji; jeśli test potrzebuje nowego typu, plan wskazuje minimalny zalążek typu na bazie (`bmad-agent-po`, fakty sesji). Bramka: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, `GATE PASS`.
- Żywe punkty planu: `not-applicable`, powód `live checks off`.

## References

- parent — brak (backlog)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-420 (powiązane DW-405, DW-414, DW-415)
- plan — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/tickets/story-moonlightquitlooptests-czekaja-na-wpis-quit-wyscig-dw-405-plan.md (poprawka `WaitLog("moonlightQuit")` ticketu 2.13)
- ci — https://github.com/fpiechowski/mediastation/actions/runs/47373998021 (commit `0775b4157f0b14b1f5088de8ee7b295b7246d2d0`, job `gate`, krok „Run the gate”)
- test — tests/MediaStation.Core.Tests/MoonlightHostTests.cs, `Rig.AdvanceUntil`, `Rig.AdvanceFor`

## Notes

- Decision: pilne, bo użytkownik chce opublikować `v0.3.0`, a wydanie czeka na zieloną bramkę; ticket idzie przed innymi biletami backlogu (2026-12-04 (auto), polecenie Backlog Lead).
- Decision: ryzyko `medium`: zmiana tylko w testach, bez logiki produkcyjnej, ale błędna poprawka zostawia bramkę czerwoną albo ukrywa regresję hosta Moonlight (2026-12-04 (auto)).
- Decision: zakres to wspólny pomocnik `Rig.AdvanceUntil` (i `AdvanceFor`, gdzie ta sama przyczyna), nie 21 osobnych poprawek; asercji czasu nie luzujemy (2026-12-04 (auto)).
- Decision: `severity: P1`, bo blokuje wydanie, a obejścia (ponowny bieg CI) nie dają pewności (2026-12-04 (auto)).
- Decision: `hitl: false`; sprawdzenie na UM760 nie dotyczy (testy, `live checks off`) (2026-12-04 (auto)).
- Assumption: przyczyna to opisany wyżej limit zegarowy; builder potwierdza ją pomiarem przed zmianą (2026-12-04 (auto)).
