---
id: 21
type: story
title: "Zamknięcie epiki: stan wpisów DW, decyzja o trzech ADR, czas bramki i zebranie odroczeń"
parent: epic-zywy-bieg-raz-na-epike
covers: [R3, R4, R5, R12]
after: ["MED-131", "MED-132"]
hitl: false
risk: low
tracker_id: "MED-133"
remote: "nimbalyst://MED-133"
tracker_status: backlog
---

# Zamknięcie epiki: stan wpisów DW, decyzja o trzech ADR, czas bramki i zebranie odroczeń

## Description

Dowód warunku „Done when” epiki, bez nowego harnessu; wzór: ostatni ticket epic-luki-mapy. (a) Stan DW z właścicielem tej epiki: zamknięte lub z Update (wskazanie wpisu i wyniku): DW-432 (decyzja: duplikat przyjęty), DW-436, DW-441, DW-449, DW-450, DW-452 (część; Update z resztą), DW-453, DW-437, DW-439 (część; Update: prefiks podkroku nie powstał), DW-442, DW-467, DW-476; DW-448 tylko jeśli któryś wpis zmienił `run-gates.ps1`. Wpisy zostają `open` z linią Update `(auto)` (data budowy) (decyzja Epic Leada z 2026-12-05, retro epic-mapa-pokrycia E2: poza Boundaries, bez ticketu): DW-431, DW-433, DW-435, DW-440, DW-444 i DW-451. Uzasadnienie: AD-22 ocenia wyjścia bez linii `STEP` jako `could-not-run no-step-line`, a każda z tych poprawek zmienia kod wyjścia albo to, co check sprawdza; pierwszy żywy bieg pokaże, czy któryś z nich trzeba podnieść do ticketu naprawczego. (b) Trzy ADR z retro epic-mapa-pokrycia nie są zapisane w repo: decyzja (auto) z tego cięcia: AD-22 niesie już „strażnika kroków w teście mapy” (akapit „Protokół kroków”, punkt o strażniku L0) i „check czyta mapę w czasie biegu” (punkt o polu `excluded` i `check-netflix-dpad`), więc ADR `tools/adr-steps-guard-lives-in-the-map-test.md` i `tools/adr-check-reads-the-coverage-map-at-run-time.md` nie powstają. AD-22 nie niesie decyzji „żywe checki nie mają szwu `-Io`” (`tools/adr-live-checks-have-no-io-seam.md`); jej brak to Open dla Winstona (przez Initiative Leada), a ten wpis nie edytuje architektury i nie pisze ADR. Ticket zapisuje tę decyzję w Notes epiki. (c) Czas bramki: suma kroków z raportu `GATE PASS` zapisana w planie i porównana z bazą z AD-20 („Czas bramki”): ok. 1200 s (ALDER, 2026-12-12, bez `__COMPAT_LAYER`; 1208 s w bramce końcowej epic 5) albo z nowszą bazą, którą Epic Lead zmierzył na `master` przed pierwszym scaleniem (X7); 1357 s z epic 4 było ze zmienną i nie jest bazą. Przyrost ponad 2 min od bazy wymaga osobnej decyzji Epic Leada (AD-20). (d) `live_run` jest `false`, a `grep` nie znajduje `live_checks` (wpis 18). (e) Ticket zbiera tylko to, co plany wpisów 1-20 odroczyły jako `deferred` w tej epice (rola przeglądu porządkowego). Wpisy DW-479..489 z epic 5 mają właściciela `backlog`; ten wpis ich nie zbiera. DW-431 ma już Update z ticketu 5.7 (2026-12-12, zakres obejmuje też odroczenie D3 planu 3.8); ten wpis dopisuje tylko decyzję epiki. DW-476 przejmuje epika (zob. wpis 9). Nowe pozycje mapy z innym właścicielem (dodane po 2026-12-12) wpisuje do planu jako wynik, nie zmienia ich.
Decision (2026-12-11 (auto), Sofia): osobny „Refactor sweep” odrzucony, jak w epic-luki-mapy: epika zmienia narzędzia i opisy flow, a ten wpis zbiera odroczenia.
Pliki: `deferred-work.md`, plan i Notes epiki; pliki z odroczeń wpisów 1-20.

## Requirements

Verify: (1) Tabela w planie: każdy z wpisów DW z listy (a) z wynikiem (zamknięty, Update albo „bez ticketu” z powodem); `deferred-work.md` zgodny z tabelą. (2) `tools/live-run.ps1 -SelfTest` i test mapy w bramce zielone; `GATE PASS`, `MAP ... gap` bez wzrostu. (3) Czas bramki w planie z poleceniem i porównaniem z bazą (ok. 1200 s z AD-20 albo baza z Notes). (4) Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
