---
id: 48
type: story
title: "Pomoc `check-netflix-dpad` mówi prawdę o polu `excluded` mapy"
parent: backlog
covers: []
after: [40, 42]
assignee: ""
refined: true
hitl: false
risk: low
tracker_id: "MED-161"
remote: "nimbalyst://MED-161"
tracker_status: done
---

# Pomoc `check-netflix-dpad` mówi prawdę o polu `excluded` mapy

## Description

Tekst pomocy (comment-based help) `tools/check-netflix-dpad.ps1` mówi dziś (linie 88-89): „The map has no `excluded` field for this check: DW-94 and DW-96 are done since 7.27, so a run counts all steps 1-17”. Po backlog-40 (DW-503) pozycja `check-netflix-dpad#17` w `tools/coverage-map.json` ma pole `excluded` z otwartym wpisem DW kroku 17. Tekst jest wtedy fałszywy.

Po zmianie pomoc nazywa prawdziwy stan mapy: które kroki tego checku mają pole `excluded`, z którym wpisem DW, i że problem takiego kroku idzie do dowodu, ale nie do kodu wyjścia. Tylko tekst pomocy się zmienia.

Priorytet niski (P3). Kolejność: po backlog-40 (dodaje pole) i po backlog-42 (zmienia ten sam plik, wczesne wyjścia).

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `Get-Help tools/check-netflix-dpad.ps1 -Full` w PowerShell 7 pokazuje nowy tekst; plan zapisuje stary i nowy akapit oraz pole `excluded` pozycji `check-netflix-dpad#*` z `tools/coverage-map.json` po scaleniu backlog-40; `git diff` zmienia tylko blok pomocy; `pwsh -NoProfile -File tools/check-dpad-verdict.ps1` zielony; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Pomoc zgadza się z mapą**
   **Given** `tools/coverage-map.json` po backlog-40
   **When** builder czyta pomoc `check-netflix-dpad.ps1`
   **Then** pomoc wymienia każdy krok tego checku z polem `excluded` i jego wpis DW, tak jak w mapie

2. **REQ-02: Fałszywe zdanie znika**
   **Given** nowy tekst pomocy
   **When** builder szuka zdania „The map has no `excluded` field for this check”
   **Then** tego zdania nie ma w pliku

3. **REQ-03: Pomoc nie wiąże się z numerem na stałe, gdy mapa się zmieni**
   **Given** wpis DW kroku 17, który kiedyś zamknie ticket i usunie pole
   **When** builder pisze nowy tekst
   **Then** tekst mówi, że `Get-MapExclusions` czyta wykluczenia z mapy przy starcie
   **And** tekst podaje krok 17 i jego wpis DW jako stan z datą albo ticketem

4. **REQ-04: Kod się nie zmienia**
   **Given** zmiana
   **When** builder porównuje plik przed i po
   **Then** poza blokiem pomocy plik jest taki sam

## Boundaries

- Poza ticketem: `tools/coverage-map.json`, `tools/coverage-map.schema.md`, logika checku (`Get-MapExclusions`, `Get-DpadVerdict`, kroki 1-17), wczesne wyjścia (backlog-42), inne checki.
- Must not change: wynik i linie `STEP` checku.

## References

- parent — brak (backlog)
- prerequisite — _bmad-output/backlog/story-mapa-znane-czerwone-kroki-osk-f5-i-dpad-17-maja-pole-exclude.md (backlog-40, DW-503, pole `excluded` kroku 17)
- prerequisite — _bmad-output/backlog/story-wczesne-wyjscia-check-netflix-dpad-check-browserhost-e2e-i-c.md (backlog-42, ten sam plik)
- schema — tools/coverage-map.schema.md, pole `excluded`
- check — tools/check-netflix-dpad.ps1, blok pomocy (dziś linie 88-89)

## Notes

- Decision: osobny mały ticket backlogu, P3, ryzyko `low`: błąd jest tylko w tekście pomocy, produkt i wynik checku się nie zmieniają (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: `after` = backlog-40 i backlog-42: 40 daje pole, które tekst opisuje; 42 zmienia ten sam plik (2026-12-22 (auto)).
- Decision: bez nowego wpisu DW: reguły repo nie wymagają wpisu dla ticketu, który sam opisuje pracę (2026-12-22 (auto)).
- Decision: bez `tools/run-gates.ps1` w `verify`: zmiana jest tylko w komentarzu; bramkę scalenia uruchamia Backlog Lead według swoich reguł (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- 2026-12-23 (auto): zmergowany razem z backlog-43 i 48 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `fb933e97`.
