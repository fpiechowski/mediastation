---
id: 20
type: story
title: "AGENTS.md: reguła o foreground.lock z MS_FOREGROUND_LOCK_OWNER, o przełączniku live_run i o znanym czerwonym kroku z pola excluded"
parent: epic-zywy-bieg-raz-na-epike
covers: [R3, R4, R5]
after: ["MED-119", "MED-121", "MED-124", "MED-130"]
hitl: false
risk: low
tracker_id: "MED-132"
remote: "nimbalyst://MED-132"
tracker_status: backlog
---

# AGENTS.md: reguła o foreground.lock z MS_FOREGROUND_LOCK_OWNER, o przełączniku live_run i o znanym czerwonym kroku z pola excluded

## Description

Done when 3 i 4. W `AGENTS.md`: (a) akapit o `foreground.lock` (ostatni punkt „Acceptance and verification”): lock pisze tylko skrypt biegu `tools/live-run.ps1`, dziecko dostaje `MS_FOREGROUND_LOCK_OWNER`, a lock z `pid` tej zmiennej jest dla niego wolny; `pause-measure.ps1` locka nie pisze (wpis 12); `Get-ForegroundLockState` i `Wait-ForegroundLock` zachowują reguły stanu (plik nieobecny, `pid` martwy, `pid` użyty ponownie, nieczytelny plik starszy niż 5 s); (b) reguła o znanym czerwonym kroku („A live check (`tools/check-*`) with a known red step is excluded from its verdict explicitly...”) zmienia się na „pole `excluded` mapy (`tools/coverage-map.json`, wpis `DW-<n>`) wyklucza krok; skrypt biegu ocenia go jako `excluded`; nie wykluczaj kroków ręcznie w planie” (wpis 7); (c) wpis „Known pitfalls” o `__COMPAT_LAYER` (zdanie „Remove this entry when DW-476 is done”) znika, bo DW-476 jest zamknięty (wpis 9); jeśli wpis 9 nie zamknął DW-476, ten wpis go zostawia i zapisuje powód w planie; (d) reguły o przełączniku `live_run` (włączenie to decyzja użytkownika; skrypt czyta tylko ten klucz) w „Still the user's”, spójnie z wpisem 18. Ticket najpierw sprawdza cudze niezacommitowane zmiany `AGENTS.md` (Notes z 2026-12-02) i zachowuje reguły CRLF/LF pliku (znana pułapka ALDER: edycje przez PowerShell, po każdej edycji `git diff --stat`).
Pliki: `AGENTS.md`.
Recheck przy epic 5: `AGENTS.md` zmienia także Process Lead; scal `master` i zachowaj cudze zdania.

## Requirements

Verify: (1) `grep` w planie: `MS_FOREGROUND_LOCK_OWNER` i `excluded` występują w `AGENTS.md`; „known red step” z ręcznym wykluczeniem w planie nie występuje; pułapka `__COMPAT_LAYER` usunięta, gdy DW-476 jest zamknięty. (2) `git diff --stat`: zmieniono tylko zamierzone linie, bez zmiany końców linii reszty pliku. (3) Bramka raz: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` daje `GATE PASS`. (4) Wpis jest samodzielny: tekst, `verify` i ścieżki wystarczą, by wysłać go jako `process:` (zob. Notes epiki, Open question z 2026-12-12).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
