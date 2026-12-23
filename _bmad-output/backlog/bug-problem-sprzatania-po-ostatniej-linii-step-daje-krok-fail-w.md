---
id: 49
type: bug
title: "Problem sprzątania po ostatniej linii STEP daje krok FAIL w checkach browserhosta i moonlight-host"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P1
risk: medium
tracker_id: "MED-164"
remote: "nimbalyst://MED-164"
tracker_status: in-progress
---

# Problem sprzątania po ostatniej linii STEP daje krok FAIL w checkach browserhosta i moonlight-host

## Description

Źródło: DW-562, DW-433 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-562, DW-433.

Skrypt biegu `tools/live-run.ps1` ocenia pozycję tylko po liniach `STEP`; kodu wyjścia nie czyta. W siedmiu checkach końcowa rama `Invoke-RunCleanup` biegnie poza oknem każdego kroku. Problem sprzątania (np. nieudany powrót kopii `apps.json`) daje wtedy `VERDICT FAIL` i kod 1, ale każda linia `STEP` ma `PASS`. Żywy bieg jest zielony, a plik użytkownika może zostać zmieniony.

Stan w kodzie (2026-12-23, `3cc7ab80`): w `check-browserhost-action`, `-reload`, `-reconnect`, `-restart`, `-tracer` krok `log`, a w `-errors` krok `E`, jest zapisany w `try`, przed ramą. W `check-moonlight-host.ps1` rama stoi między zapisem kroku `M7` a początkiem okna kroku `config`, więc jej problem nie należy do żadnego kroku. Dobre wzory: krok `10` w `check-browserhost-adopt.ps1` i krok `cleanup` w `check-netflix-pause.ps1`.

Priorytet wysoki (P1). Kolejność: bez zależności; może biec obok innych ticketów.

Pliki, które ticket zmienia: `tools/check-browserhost-action.ps1`, `tools/check-browserhost-reload.ps1`, `tools/check-browserhost-reconnect.ps1`, `tools/check-browserhost-restart.ps1`, `tools/check-browserhost-tracer.ps1`, `tools/check-browserhost-errors.ps1`, `tools/check-moonlight-host.ps1`, `tools/check-checks-module.ps1`, `tools/coverage-map.json`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

1. Weź check z listy i akcję sprzątania, która rzuca po zapisie ostatniego kroku.
2. Przeczytaj linie `STEP` i kod wyjścia.
3. Wynik: każda linia `STEP` ma `PASS`, a kod wyjścia to 1. Oczekiwane: co najmniej jedna linia `STEP <krok> FAIL`.

## Cause Hypothesis

Okno ostatniego kroku kończy się przed ramą `Invoke-RunCleanup`.

## Acceptance Criteria

1. **BUG-01: Problem sprzątania daje krok FAIL**
   **Given** każdy z siedmiu checków i akcja sprzątania, która rzuca po ostatnim kroku scenariusza
   **When** check drukuje linie `STEP`
   **Then** co najmniej jeden krok z `$Steps` ma `FAIL`, a żaden krok nie dostaje drugiej linii

2. **BUG-02: Czyste sprzątanie nie zmienia wyniku**
   **Given** bieg bez problemu sprzątania
   **When** check drukuje linie `STEP`
   **Then** kroki scenariusza mają te same wyniki co przed zmianą

3. **BUG-03: Reguła pilnuje wszystkich checków**
   **Given** reguła AST w `tools/check-checks-module.ps1` na każdym żywym checku z końcową ramą
   **When** rama stoi poza oknem kroku
   **Then** reguła jest czerwona i podaje check; na checkach po zmianie jest zielona, a przypadek ujemny jest czerwony

4. **BUG-04: Mapa zna nowe kroki**
   **Given** nowy krok (np. `cleanup`), gdy builder wybrał ten kształt
   **When** biegnie `tools/test-coverage-map.ps1`
   **Then** każdy nowy krok ma pozycję w `tools/coverage-map.json` z tym samym `run` co reszta checku, a test mapy jest zielony

5. **BUG-05: Wpisy są zamknięte**
   **Given** wpisy DW-562, DW-433
   **When** ticket się kończy
   **Then** każdy z nich ma `status: done` z datą, linię `Update` z dowodem i odnośnik do backlog-49

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe przypadki i reguła są czerwone na starej logice i zielone po zmianie; `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`, potem `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`, oba zielone; `pwsh -NoProfile -File tools/test-coverage-map.ps1` zielony; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

## Boundaries

- Poza ticketem: zapis kroków w module (backlog-50), filtr celu strony (backlog-59), kształt `VERDICT` i kody wyjścia.
- Must not change: to, co kroki scenariuszy sprawdzają; `tools/live-run.ps1`.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-562, DW-433 (źródło)
- context — tools/check-browserhost-adopt.ps1 (krok `10`), tools/check-netflix-pause.ps1 (krok `cleanup`): wzory
- context — tools/coverage-map.schema.md
- context — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Protokół kroków”

## Notes

- Decision: DW-433 i DW-562 to jedna wada; DW-433 nie zna `tracer`, `reconnect` i `moonlight-host` (2026-12-23 (auto), Sofia).
- Decision: ticket dodaje regułę do istniejącego checku `check-checks-module`; nie ma nowego kroku bramki ani nowego czystego checku (2026-12-23 (auto)).
- Decision: kształt poprawki (nowy krok `cleanup` albo linie `STEP` po ramie) wybiera builder; zalecany jest krok `cleanup` (2026-12-23 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-23 (auto)).
