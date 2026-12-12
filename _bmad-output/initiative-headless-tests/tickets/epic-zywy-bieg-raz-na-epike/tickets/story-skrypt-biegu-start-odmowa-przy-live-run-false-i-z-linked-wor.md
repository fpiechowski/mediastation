---
id: 17
type: story
title: "Skrypt biegu: start (odmowa przy live_run=false i z linked worktree), własny worktree na master, pętla pozycji"
parent: epic-zywy-bieg-raz-na-epike
covers: [R3, R4]
after: ["MED-123", "MED-124", "MED-128"]
hitl: false
risk: high
tracker_id: "MED-129"
remote: "nimbalyst://MED-129"
tracker_status: backlog
---

# Skrypt biegu: start (odmowa przy live_run=false i z linked worktree), własny worktree na master, pętla pozycji

## Description

AD-21 (kroki 1, 3, 4, 5, 6, 7 skryptu). W `tools/live-run.ps1`: (1) odmowa przy `live_run = false` w `_bmad/custom/fp-lead-core.toml` (`could-not-run`, powód `live-run-off`; brak klucza = `false`; skrypt czyta tylko ten klucz, nie czyta `live_checks`) i przy starcie z linked worktree (`could-not-run`, powód `worktree`); (2) po sprawdzeniu bezczynności (wpis 11): `foreground.lock` (wpis 12); (3) własny odłączony worktree na `master` (seed: `%LOCALAPPDATA%\MediaStation\live-runs\tree`): `npm ci`, `npm run contracts`, `npm run build:page`, `dotnet publish`; skrypt nigdy nie używa `node_modules` ani buildów głównego checkoutu i zapisuje SHA; polecenia budowy to szew (w teście fałszywe, które drukują wynik zadany w teście); (4) pozycje biegu po kolei (plan z wpisu 6), z mutexem bramki dla L5 (wpis 16), checki jako dzieci z `MS_FOREGROUND_LOCK_OWNER`; (5) zwolnienie mutexu i locka w `finally`; raport (wpis 8). Parametr `-Trigger` (`epic`, `backlog`, `probe`, `measure`) i `-Scope` trafiają do raportu. Test całości na fałszywych checkach: dwa fałszywe checki (zielony i z `FAIL` kroku) i fałszywe polecenia budowy dają raport z oczekiwanym werdyktem i kodem wyjścia. Nie startuje żadnego prawdziwego checku. DW-432 i DW-437 są rozstrzygnięte we wpisie 6.
Pliki: `tools/live-run.ps1` (i pliki funkcji), testy skryptu; `_bmad/custom/fp-lead-core.toml` czytany tylko (klucz `live_run` powstaje we wpisie 18).
Recheck (epic 5 scalona): wpis nie zależy od mapy ani bramki. `web/package.json` ma 2026-12-12 skrypty `contracts`, `build:shell` i `build:page`; `contracts` biegnie przed `typecheck` (AGENTS.md, „Web tests”). Polecenia budowy czytaj z `web/package.json` i `tools/` na swoim `master`, nie z pamięci.

## Requirements

Verify: (1) Przypadki: `live_run` nieobecny albo `false` daje `could-not-run live-run-off` (kod 2, linia `LIVE-RUN`), nic nie jest wykonane i nie powstaje lock; start z linked worktree daje `could-not-run worktree`; z `live_run = true` na fałszywych poleceniach i fałszywych checkach: raport zgodny, SHA zapisane, worktree skryptu użyty (nie checkout głównego), lock i mutex zwolnione po biegu i po wyjątku. (2) Przypadek ujemny: skrypt czytający `live_checks` jest czerwony w teście (klucz `live_checks = true` przy `live_run = false` nadal odmawia). (3) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
