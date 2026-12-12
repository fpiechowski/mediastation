---
id: 13
type: story
title: "Żywy check i sonda Node odmawiają bez skryptu biegu: could-not-run not-under-runner (AD-21)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-124"]
hitl: false
risk: medium
tracker_id: "MED-125"
remote: "nimbalyst://MED-125"
tracker_status: backlog
---

# Żywy check i sonda Node odmawiają bez skryptu biegu: could-not-run not-under-runner (AD-21)

## Description

AD-21 („Tylko przez skrypt”): check w trybie żywym (bez `-SelfTest`) bez zmiennej `MS_FOREGROUND_LOCK_OWNER` kończy się `could-not-run` z powodem `not-under-runner`; wyjątek to jawny przełącznik dla człowieka (seed: `-Manual`), którego agent nie używa. Sondy Node na koncie odmawiają tak samo. Rozwiązanie centralne, bez zmiany każdego z 28 checków: odmowa w funkcji modułu, którą każdy żywy check woła przed pierwszym działaniem (`Wait-ForegroundLock` albo wspólny punkt wejścia, którego builder szuka w `tools/check-*.ps1`), z przełącznikiem `-Manual` przekazywanym przez środowisko albo parametr; dla sond Node odpowiednik w `tools/netflix-probe-common.mjs`. Nowy powód `not-under-runner` jest w liście `$script:StepReasons`, jeśli go nie ma (zmiana listy to zmiana AD-22: Open w handoffie); linie `STEP` kroków dostają `COULD-NOT-RUN not-under-runner`. Reguła w `tools/check-checks-module.ps1` pilnuje, że każdy żywy check ma tę odmowę (AST na wspólny punkt wejścia) z przypadkiem ujemnym. Decyzja (auto): wpis wykonuje AD-21 dosłownie; skutek uboczny: odbiór użytkownika (`fp-acceptance`) uruchamia checki z `-Manual`, i ten przełącznik jest opisany w pomocy checków. To zmienia, jak człowiek odpala checki (Open w handoffie).
Pliki: `tools/MediaStation.Checks.psm1`, `tools/netflix-probe-common.mjs` (+ test), `tools/check-checks-module.ps1`, ewentualnie pomoc checków. Zdanie o `-Manual` w `.agents/skills/fp-acceptance/SKILL.md` to warstwa agentów: nie jest pracą tego wpisu, tylko linią `process:` Epic Leada po scaleniu (Notes z 2026-12-11, pkt 3).
Recheck przy epic 5: brak; przypadki dopisz obok istniejących.

## Requirements

Verify: (1) Przypadki bramki: bez `MS_FOREGROUND_LOCK_OWNER` i bez `-Manual` wspólny punkt wejścia zwraca `could-not-run not-under-runner`; ze zmienną działa; z `-Manual` działa; `-SelfTest` nie jest odmawiany. (2) Test Node sondy: to samo. (3) Reguła AST: check bez wywołania punktu wejścia jest czerwony (przypadek ujemny). (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
