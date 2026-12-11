---
id: 11
type: story
title: "Skrypt biegu: bezczynność przed pozycjami i między nimi, hak wejścia LL (user-returned), wpis idleVerdict"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4]
after: ["MED-120", "MED-122"]
hitl: false
risk: high
tracker_id: "MED-123"
remote: "nimbalyst://MED-123"
tracker_status: backlog
---

# Skrypt biegu: bezczynność przed pozycjami i między nimi, hak wejścia LL (user-returned), wpis idleVerdict

## Description

Done when 2; AD-21 („Między pozycjami i w trakcie pozycji”); R4. W `tools/live-run.ps1`: (a) przed pierwszą pozycją wynik `busy` kończy bieg bez locka (`could-not-run`, powód `busy`, kod 2, linia `LIVE-RUN could-not-run ...`); `could-not-run locked` tak samo; (b) między pozycjami sygnał `input` znaczy „brak wejścia od końca poprzedniej pozycji”, bo pozycje same wstrzykują wejście; `busy` między pozycjami kończy bieg, zwalnia lock, a reszta pozycji dostaje `could-not-run`; (c) w trakcie pozycji hak LL słucha wejścia i odróżnia wstrzyknięte (`LLKHF_INJECTED`, `LLMHF_INJECTED`) od realnego: realne wejście kończy pozycję jako `could-not-run` z powodem `user-returned`, nie `fail`. Decyzja o realnym wejściu to czysta funkcja na zdarzeniach z flagą (test bez pulpitu); sam hak Win32 to cienka warstwa, jej prawdziwy bieg należy do przypadku pulpitu, którego build nie uruchamia (`-DesktopOnly` dopiero we wpisie 14, więc ten wpis tylko deklaruje, że hak nie ma testu bez pulpitu, i zapisuje to w planie). (d) Każda decyzja to wpis `idleVerdict` w `run.jsonl` (dowód R4). Wynik z linią `user-returned` jest powodem z listy `$script:StepReasons`; jeśli go nie ma, builder dodaje go razem z AD-22 (Open w handoffie) albo używa `busy`; decyzja w planie.
Pliki: `tools/live-run.ps1` (i plik funkcji), `tools/MediaStation.Checks.psm1` (lista powodów, jeśli trzeba).
Recheck przy epic 5: brak.

## Requirements

Verify: (1) Fałszywe fakty: `busy` przed pierwszą pozycją, żadna pozycja nie biegnie, nie powstaje lock, kod 2; `busy` między pozycjami zwalnia lock i daje reszcie `could-not-run`; zdarzenie realne w trakcie pozycji daje `could-not-run user-returned`, wstrzyknięte nie. (2) `run.jsonl` ma wpis `idleVerdict` z polami AD-21 przy każdej decyzji. (3) Przypadek ujemny: odwrócenie flagi `injected` daje czerwień. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
