---
id: 10
type: story
title: "Zamknięcie epiki: stan wpisów DW, czas bramki, kolejka decyzji użytkownika i zebranie odroczeń"
parent: epic-nocna-sonda-dryfu
covers: [R4, R6, R11]
after: ["MED-143", "MED-144"]
hitl: false
risk: low
tracker_id: "MED-145"
remote: "nimbalyst://MED-145"
tracker_status: backlog
---

# Zamknięcie epiki: stan wpisów DW, czas bramki, kolejka decyzji użytkownika i zebranie odroczeń

## Description

Dowód warunku „Done when” epiki, bez nowego harnessu; wzór: ostatni ticket epic-luki-mapy i epiki 6. (a) Stan DW z właścicielem tej epiki: DW-469 zamknięty (wpis 2); DW-468 ma Update (sondy zmigrowane, checki zostają); DW-490 (kopie flag Edge w ręcznych sondach; właściciel `backlog`, bez ticketu tej epiki) zostaje `open`; ticket tylko sprawdza, że wpis nadal jest prawdziwy. Builder sprawdza `rg 'owner:.*nocna' _bmad-output/**/deferred-work.md` i opisuje każdy znaleziony wpis w tabeli planu (zamknięty, Update, „bez ticketu” z powodem). (b) Czas bramki: suma kroków z raportu `GATE PASS` zapisana w planie i porównana z ostatnią wartością w Notes epiki 6 albo epiki 5 (builder czyta aktualną; AD-20); przyrost ponad 2 min wymaga osobnej decyzji Epic Leada. (c) Lista kroków, które czekają na użytkownika i nie są zrobione przez build (Notes epiki, jedna linia na krok): włączenie `live_run`; ustawienia nocy na ALDER (sen, wygaszacz, blokada); zalogowany profil Netflixa na ALDER; pomiar ekranów (wpis 9; jeden bieg po `live_run` i profilu); wpisanie wyniku pomiaru i okna godzin do `tools/drift-probe.config.json` i do AD-23 (Winston przez Initiative Leada); rejestracja zadania (`tools/register-drift-probe-task.ps1 -Register`) po oknie; decyzja o `allowLocked`. Ticket nie wpisuje wyniku pomiaru, którego nie było: Done when 1 epiki zostaje czekające na użytkownika, a Notes tak to mówią. (d) `live_run` jest `false` w `_bmad/custom/fp-lead-core.toml`, zadanie `MediaStation-DriftProbe` nie jest zarejestrowane, a `tools/install.ps1` nie ma śladu zadania (komendy i wyniki w planie). (e) Ticket zbiera tylko to, co plany wpisów 1-9 odroczyły jako `deferred` w tej epice (rola przeglądu porządkowego). Osobny „Refactor sweep” odrzucony (Decision w Notes epiki).
Pliki: `deferred-work.md`, plan i Notes epiki; pliki z odroczeń wpisów 1-9.
Recheck przy epic 5 i 6: brak.

## Requirements

Verify: (1) Tabela w planie: każdy wpis DW z listy (a) z wynikiem; `deferred-work.md` zgodny z tabelą. (2) `GATE PASS`, `MAP ... gap` bez wzrostu; czas bramki w planie z poleceniem i porównaniem. (3) Notes epiki ma listę kroków użytkownika (c) i nie ma wyniku pomiaru, którego nie było. (4) Komendy z (d) i ich wyniki w planie. (5) Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
