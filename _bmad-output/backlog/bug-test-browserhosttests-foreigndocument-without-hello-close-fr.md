---
id: 44
type: bug
title: "Test `BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` pada w pełnej bramce (`navigateFailed`)"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
severity: P2
tracker_id: "MED-157"
remote: "nimbalyst://MED-157"
tracker_status: done
---

# Test `BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info` pada w pełnej bramce (`navigateFailed`)

## Description

Źródło: DW-520 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-520.

Test pada w pełnej bramce z `Actual: navigateFailed`, a uruchomiony sam przechodzi. Gałąź, na której padł, nie zmieniała `src/` ani `tests/`. Czerwona bramka bez winy kodu zatrzymuje merge ticketu i zmusza Leada do decyzji (6.16 był scalony po takim `GATE FAIL`, retro epic-zywy-bieg-raz-na-epike, E2). Po poprawce test nie zależy od czasu ani od obciążenia maszyny. Ticket zmienia tylko test i jego pomocniki, nie `src/`, chyba że builder znajdzie prawdziwy błąd w BrowserHost: wtedy opisuje go pod `Open`, nie buduje go tutaj.

Priorytet średni (P2). Kolejność: dowolna; ticket nie dotyka plików innych ticketów backlogu.

## Reproduction

1. Bramka `tools/run-gates.ps1 -Ref 6.16-review` po patchach review (commit `e24b8e9c`), ALDER: krok `dotnet-test`, `failed: MediaStation.Core.Tests.BrowserHostTests.ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info`, `Actual: navigateFailed`; `DOTNET passed=6440 failed=1 skipped=0 desktopExcluded=110` (log `%TEMP%\mediastation-briefs\6.16-review-gate.log`, jeśli jeszcze jest).
2. Ten sam test sam: `dotnet test tests/MediaStation.Core.Tests --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu"`: exit 0, 1 passed.
3. Bramka builda na `a59bf74a` (ten sam kod .NET): `DOTNET passed=6441 failed=0`. Bramka `-Ref 6.21` (`43222fc5`): test zielony. Jeden zielony bieg nie dowodzi, że wyścig zniknął.
4. Actual: test raz czerwony, raz zielony na tym samym kodzie. Expected: zielony w każdym biegu, także pod obciążeniem CPU.

## Cause Hypothesis

Hipoteza; builder potwierdza ją pomiarem przed zmianą. Test używa sztucznego zegara i terminu nawigacji. Pod obciążeniem pełnej bramki jeden krok testu (przesunięcie zegara `AdvanceTo`, termin nawigacji albo kolejność zdarzeń hosta) wypada w innej kolejności, więc host zgłasza `navigateFailed` przed oczekiwanym zdarzeniem. Ten sam kształt miał DW-149 w `BrowserHostTests.Smoke`. Pokrewna przyczyna jest w DW-485: `TestWait.AdvanceUntil` przesuwa sztuczny zegar bez bariery terminu hosta.

## Acceptance Criteria

1. **BUG-01: Test jest deterministyczny**
   **Given** test `ForeignDocument_without_hello_close_from_the_menu_logs_the_dropped_prepare_close_as_info`
   **When** biegnie 20 razy z rzędu lokalnie i 20 razy pod obciążeniem CPU (patrz Verification)
   **Then** wszystkie biegi są zielone, a test czeka na stan hosta, nie na czas ścienny

2. **BUG-02: Test dowodzi poprawki**
   **Given** zmieniony test
   **When** biegnie na starej logice z atrapą, która wymusza wolną ścieżkę (np. opóźnienie kroku, który hipoteza wskazuje)
   **Then** test pada na asercji (nie na błędzie kompilacji); gdy stanu „przed” nie da się odtworzyć, plan zapisuje powód i dowód zastępczy

3. **BUG-03: Brak zmian w `src/`**
   **Given** diff ticketu
   **When** builder go przegląda
   **Then** diff nie zmienia `src/`; prawdziwy błąd BrowserHost, gdy jest, idzie pod `Open` jako nowy ticket

4. **BUG-04: Podobne testy są wymienione**
   **Given** testy `BrowserHostTests` z tym samym wzorcem (termin nawigacji na sztucznym zegarze bez czekania na stan)
   **When** builder je przegląda
   **Then** plan wymienia je z decyzją (poprawione w tym tickecie albo nowy wpis DW), a gdy ich nie ma, pisze „brak”

5. **BUG-05: Bramka przechodzi**
   **Given** gałąź ticketu
   **When** `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` biegnie raz
   **Then** wynik to `GATE PASS`

6. **BUG-06: DW-520 jest zamknięty**
   **Given** wpis DW-520
   **When** ticket się kończy
   **Then** DW-520 ma `status: done` z datą, odnośnikiem do backlog-44 i potwierdzoną przyczyną

7. **BUG-07: Lub: poprawka nie jest potrzebna, z dowodem**
   **Given** reprodukcja
   **When** pomiar pokazuje 40 zielonych biegów (20 lokalnie, 20 pod obciążeniem) i przyczyna nie istnieje
   **Then** dowód jest w Notes planu i zastępuje BUG-01 do BUG-04; DW-520 dostaje linię `Update` z dowodem

## Verification

- Na bieżącej maszynie (zapisz jej nazwę w planie), po jednym `dotnet build`: pętla `1..20 | ForEach-Object { dotnet test tests/MediaStation.Core.Tests --no-build --filter "Category!=Desktop&FullyQualifiedName~ForeignDocument_without_hello_close_from_the_menu" }`, bez aplikacji, Edge i żywych sprawdzeń. Obciążenie CPU: N procesów PowerShell z pętlą `while ($true) { }` (N = liczba rdzeni logicznych), te same 20 biegów, potem stop procesów. Raz `dotnet test --filter "Category!=Desktop"`. Bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`.
- Żywe punkty planu: `not-applicable`, powód `live checks off`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-520 (źródło), DW-149 (ten sam kształt w `BrowserHostTests.Smoke`), DW-485 (`TestWait` bez bariery terminu hosta)
- source plan — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/tickets/story-skrypt-biegu-mutex-local-mediastation-gate-na-czas-pozycji-l-plan.md, `## Independent review`
- test — tests/MediaStation.Core.Tests/BrowserHostTests.ForeignDocument.cs, tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, E2, E3, P4

## Notes

- Decision: DW-520 to ticket backlogu (właściciel `backlog`, retro E3) (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: `severity: P2`, ryzyko `low`: zmiana tylko w teście; błąd poprawki zostawia bramkę czasem czerwoną, ale nie ukrywa regresji produktu (2026-12-22 (auto)).
- Decision: test nie dostaje cechy `Category=Desktop`: nie otwiera okna i nie bierze pierwszego planu (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- Assumption: przyczyną jest wyścig sztucznego zegara z terminem nawigacji pod obciążeniem; builder potwierdza to pomiarem przed zmianą (2026-12-22 (auto)).
- 2026-12-22 (auto): zmergowany razem z backlog-39, 40, 42 i 44 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `33361e58`.
