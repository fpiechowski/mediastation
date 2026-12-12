---
id: 2
type: story
title: "Checki dpad, audio-tiles i smoke: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-113"]
hitl: false
risk: medium
tracker_id: "MED-115"
remote: "nimbalyst://MED-115"
tracker_status: in-progress
---

# Checki dpad, audio-tiles i smoke: tekst zatrzymania na powód przez Get-StopReason (DW-450, DW-452)

## Description

Praca (1), część checków. Zamienia kopie reguły „tekst zatrzymania → powód STEP” i zapisu brakujących kroków w `tools/check-netflix-dpad/verdict.ps1` (z `steps-01-02-start-gate.ps1`, DW-450), `tools/check-audio-tiles.ps1` i `tools/check-smoke.ps1` na `Get-StopReason` i wspólną funkcję brakujących kroków z wpisu 1. Zatrzymanie po porażce produktu daje `FAIL` kroku, nie `NOT-APPLICABLE` bez powodu (DW-450). Kod wyjścia i tekst `VERDICT` checku zostają, bo AD-22 zostawia kod wyjścia człowiekowi; builder zmienia je tylko tam, gdzie bez tego krok miałby pusty powód, i zapisuje to w planie. Self-test każdego z trzech checków dostaje przypadek: tekst zatrzymania, który dawał `NOT-APPLICABLE` bez powodu, daje teraz `FAIL` (albo `COULD-NOT-RUN` z powodem z listy, gdy to zasób). Check nie zmienia kroków ani tego, co sprawdza.
Pliki: `tools/check-netflix-dpad/verdict.ps1`, `tools/check-netflix-dpad/steps-01-02-start-gate.ps1`, `tools/check-audio-tiles.ps1`, `tools/check-smoke.ps1`, `tools/check-dpad-verdict.ps1` (jeśli testuje kopię), `tools/coverage-map.json` tylko jeśli nazwa przypadku `selftest:` w mapie się zmienia (nie zmieniaj nazw przypadków, które mapa wskazuje).
Recheck (epic 5 scalona): diff od `6ce7fd2e` do `0384cdfd` nie dotyka żadnego z tych checków; czytaj mapę i listę przypadków `selftest:` na swoim `master`.

## Requirements

Verify: (1) Self-testy trzech checków zielone w obu edycjach; nowy przypadek na każdy check: stary tekst zatrzymania nie daje już `NOT-APPLICABLE` bez powodu (przypadek czerwony na starej logice: asercja na linii `STEP`). (2) `grep` w planie: w trzech checkach nie ma własnej kopii reguły tekst → powód (lista zmienionych miejsc). (3) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
