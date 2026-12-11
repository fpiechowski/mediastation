---
id: 8
type: story
title: "Skrypt biegu: raport run.jsonl i report.json, linia LIVE-RUN, kody wyjścia i retencja"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4, R5]
after: ["MED-119"]
hitl: false
risk: medium
tracker_id: "MED-120"
remote: "nimbalyst://MED-120"
tracker_status: backlog
---

# Skrypt biegu: raport run.jsonl i report.json, linia LIVE-RUN, kody wyjścia i retencja

## Description

AD-22 („Raport”). `run.jsonl` (JSON Lines, UTC) i `report.json` w `%LOCALAPPDATA%\MediaStation\live-runs\<runId>\` z polami z AD-22: `schemaVersion`, `runId`, `trigger` (`epic`, `backlog`, `probe`, `measure`), `scope` (`epic-<slug>`, `backlog` albo `null`), `machine` (`COMPUTERNAME`, płyta, model), `sha`, `startedAt`, `endedAt`, `verdict` (`green`, `red`, `could-not-run`), `items[]` (`id`, `mapStatus`, `result`, `reason`, `evidence`). Ostatnia linia wyjścia to `LIVE-RUN <verdict> <ścieżka report.json>`. Kody wyjścia: 0 zielony, 1 czerwony, 2 `could-not-run`. Bieg jest zielony, gdy żadna pozycja nie ma `fail` ani `could-not-run` (`not-applicable` i `excluded` nie blokują). Retencja: katalogi biegów starsze niż 90 dni skrypt usuwa na starcie. Folder raportu w teście to folder tymczasowy (parametr).
Pliki: `tools/live-run.ps1` (i plik funkcji), testy skryptu.
Recheck przy epic 5: brak zależności od liczby pozycji.

## Requirements

Verify: (1) Przypadki na fałszywych wynikach pozycji: zielony (0), jeden `fail` (1), jeden `could-not-run` (2), same `not-applicable` i `excluded` (0). (2) `report.json` ma wszystkie pola AD-22 i czyta go `ConvertFrom-Json` w obu edycjach; ostatnia linia wyjścia to `LIVE-RUN <verdict> <ścieżka>`. (3) Retencja: katalog starszy niż 90 dni znika, młodszy zostaje (fałszywy zegar albo daty plików). (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
