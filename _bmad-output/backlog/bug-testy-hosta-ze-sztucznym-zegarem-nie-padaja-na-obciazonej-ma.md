---
id: 60
type: bug
title: "Testy hosta ze sztucznym zegarem nie padają na obciążonej maszynie"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: low
tracker_id: "MED-171"
remote: "nimbalyst://MED-171"
tracker_status: in-progress
---

# Testy hosta ze sztucznym zegarem nie padają na obciążonej maszynie

## Description

Źródło: DW-485, DW-494, DW-531, DW-541 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-485, DW-494, DW-531, DW-541.

Dwie wady tej samej klasy: test zależy od szybkości maszyny.

- DW-485, DW-494, DW-531: cztery testy w `TestWaitTests.cs` mają `watch.Elapsed < 2 s`. Granica padła w co najmniej trzech bramkach na ALDER (2,3 s, 3,1 s, 3,5 s). `AdvanceUntil` i `AdvanceUntilAsync` przesuwają zegar także wtedy, gdy host nie ma jeszcze terminu, a dokumentacja obiecuje, że szybkość maszyny nie może dać czerwieni.
- DW-541: `ReconnectAndReload` w `BrowserHostTests.DocumentReload.cs` czeka tylko na wysłanie `Page.reload`. Test potem przesuwa zegar o 30 s. Gdy host nie obsłużył jeszcze odpowiedzi, wynik to `reloadFailed`, nie `helloTimeout`. To wyścig z DW-520, który backlog-44 naprawił w `ForeignDocument`.

Priorytet średni (P2). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tests/MediaStation.Core.Tests/TestWait.cs`, `tests/MediaStation.Core.Tests/TestWaitTests.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.DocumentReload.cs`, `tests/MediaStation.Core.Tests/adr-test-waits-hang-guard-or-fake-time.md`, testy, które wołają `AdvanceUntil` (gdy zmieni się jego podpis); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Uruchom `TestWaitTests` na obciążonej maszynie: `took 00:00:03.4961743`.
2. Opóźnij odpowiedź `Page.reload` przez `FakeTransport.DelayMethod` w teście `Document_reload_without_hello_then_j4_restart_drops_prepare_close_with_no_channel_as_info`: powód to nie `helloTimeout`.

## Cause Hypothesis

Asercja mierzy zegar ścienny; test przesuwa sztuczny zegar przed odpowiedzią hosta.

## Acceptance Criteria

1. **BUG-01: Bez granicy zegara ściennego**
   **Given** testy w `TestWaitTests.cs`
   **When** builder czyta asercje
   **Then** żadna nie porównuje zmierzonego czasu ściennego z krótką granicą; dowód, że pętla nie czeka naprawdę, używa sztucznego zegara albo liczby kroków

2. **BUG-02: Strażnik czeka do swojego limitu**
   **Given** `UntilAsync` i `Until` z wstrzykniętym zegarem ściany tuż przed i tuż po `HangGuard`
   **When** warunek nigdy nie zachodzi
   **Then** przed limitem pętla czeka dalej, a po limicie pada z nazwą warunku

3. **BUG-03: Pomocnik daje to, co obiecuje**
   **Given** `AdvanceUntil` i `AdvanceUntilAsync` i host, który spóźnia się z terminem
   **When** test przesuwa zegar
   **Then** zegar nie mija terminu, którego host jeszcze nie zarejestrował, albo dokumentacja i ADR nazywają dokładną granicę pomocnika; plan podaje wybór i powód

4. **BUG-04: DocumentReload czeka na odpowiedź**
   **Given** cztery testy z DW-541 i opóźniona odpowiedź `Page.reload`
   **When** test przesuwa zegar do terminu
   **Then** host obsłużył już odpowiedź, a test z powodem `cdpLost` widzi `helloTimeout`

5. **BUG-05: Stabilność pod obciążeniem**
   **Given** zmienione testy uruchomione co najmniej 20 razy obok obciążenia procesora
   **When** plan zapisuje wyniki
   **Then** wszystkie biegi są zielone

6. **BUG-06: Wpisy są zamknięte**
   **Given** wpisy DW-485, DW-494, DW-531, DW-541
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-60

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) test z opóźnioną odpowiedzią jest czerwony na starej logice; `dotnet test MediaStation.slnx --filter "Category!=Desktop"` zielony; plan ma wynik co najmniej 20 biegów pod obciążeniem; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: `fetch-interceptor-live-body-file-answers` (reszta DW-489), testy z limitem 5-10 s (DW-479), kod produktu w `src/`, czekania ujemne bez bariery w testach 5.1, 5.3 i 5.6 (nowy wpis DW-572).
- Must not change: to, co testy sprawdzają; `HangGuard` co najmniej 30 s.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-485, DW-494, DW-531, DW-541 (źródło)
- context — tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs i BrowserHostTests.Support.cs (`DelayMethod`, wzór z backlog-44)
- context — _bmad-output/backlog/bug-test-browserhosttests-foreigndocument-without-hello-close-fr-plan.md (tabela BUG-04)

## Notes

- Decision: jeden ticket na `TestWait` i `DocumentReload`: ta sama klasa wady i ten sam projekt testów (2026-12-23 (auto), Sofia).
- Decision: DW-489 zostaje otwarty tylko dla przypadku `fetch-interceptor-live-body-file-answers` (2026-12-23 (auto)).
- Decision: czekania ujemne bez bariery z DW-485 dostają osobny wpis DW-572, bo są w kilkudziesięciu miejscach i nie czerwienią bramki (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
