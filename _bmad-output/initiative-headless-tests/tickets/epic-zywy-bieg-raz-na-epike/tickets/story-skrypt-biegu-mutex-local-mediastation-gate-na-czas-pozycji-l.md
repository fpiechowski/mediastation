---
id: 16
type: story
title: "Skrypt biegu: mutex Local\\MediaStation.Gate na czas pozycji L5"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-127"]
hitl: false
risk: medium
tracker_id: "MED-128"
remote: "nimbalyst://MED-128"
tracker_status: backlog
---

# Skrypt biegu: mutex Local\MediaStation.Gate na czas pozycji L5

## Description

Done when 6; AD-21 (krok 5, aktualizacja 2026-12-03). Na czas pozycji L5 (`desktop:`) skrypt biegu bierze mutex bramki `Local\MediaStation.Gate` (nazwa jak w `tools/run-gates.ps1`; builder czyta ją stamtąd, `-MutexName` w teście), bo testy `Desktop` i przypadki pulpitu używają tych samych plików co bramka. Gdy bramka Leada trzyma mutex, L5 czeka do limitu (parametr), a po limicie wynik pozycji to `could-not-run` z powodem `gate-mutex` albo `busy` (builder wybiera powód z listy AD-22 i zapisuje decyzję), nigdy `fail`. Mutex zwalnia `finally`. Sama bramka (AD-20) nie czyta żadnego przełącznika i tego wpisu nie dotyczy. Test na drugim procesie: proces potomny trzyma mutex o nazwie testowej; skrypt (z krótkim limitem) daje `could-not-run`; po zwolnieniu przez drugi proces ten sam skrypt bierze mutex i biegnie.
Pliki: `tools/live-run.ps1` (i plik funkcji), testy skryptu.
Recheck (epic 5 scalona): `tools/run-gates.ps1` nie zmienił się od cięcia (diff `6ce7fd2e` do `0384cdfd`); nazwa to `Local\MediaStation.Gate` (nagłówek skryptu, parametr `-MutexName`). Sprawdź na swoim `master`, że nazwa i reguła czekania się nie zmieniły. Wpis nie zmienia `run-gates.ps1`.

## Requirements

Verify: (1) Test na drugim procesie: mutex zajęty, limit krótki: pozycja L5 `could-not-run`, reszta biegu (pozycje nie-L5) biegnie; mutex wolny: pozycja biegnie i po niej mutex jest wolny (też po wyjątku). (2) Przypadek ujemny: skrypt bez mutexu jest czerwony w teście (drugi proces wchodzi w tym samym czasie). (3) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
