---
id: 11
type: story
title: "Noc sondy kończy się podsumowaniem: summary po biegu -Trigger probe (DW-554)"
parent: epic-nocna-sonda-dryfu
covers: [R6, R4]
after: ["MED-145"]
hitl: false
risk: high
tracker_id: "MED-162"
remote: "nimbalyst://MED-162"
tracker_status: backlog
---

# Noc sondy kończy się podsumowaniem: summary po biegu -Trigger probe (DW-554)

## Description

Remediacja z retro epiki (2026-12-23, `epic-nocna-sonda-dryfu-retrospective.md`: S1, D1, R1; DW-554). Część „noc bez raportu to `missed`” z Done when 3 i powiadomienie z Done when 4 są dziś spełnione tylko w narzędziu. 7.6 zbudował polecenie `summary` (`tools/drift-probe-summary.mjs`: `summary.json`, noc `missed`, `last-alert.txt`, toast), ale żaden kod go nie woła. Skrypt biegu woła tylko `tonight`, przechwycenie i ocenę (`tools/live-run/probe.ps1`, `$script:LiveRunProbeTools`). Ten wpis to naprawia. Według retro po merge'u tego wpisu z zieloną bramką werdykt maszyny to `accepted-with-open-items`.
Stan na `master` `e1623d69` (ALDER): `Invoke-LiveRunStart` (`tools/live-run/start.ps1`, ok. :479) woła `Invoke-LiveRunPipeline` (`tools/live-run/report.ps1`). Pipeline zwalnia lock w `finally`, pisze `report.json` i drukuje ostatnią linię `LIVE-RUN <verdict> <ścieżka>`. CLI `summary` przyjmuje `--config`, `--runs` i `--out`. Jego domyślny szew toastu (`toastSink`) startuje prawdziwy `powershell.exe` z toastem.
Praca:
(a) Po biegu z `-Trigger probe` skrypt biegu woła raz `node tools/drift-probe-summary.mjs summary` z `--config <drzewo biegu>\tools\drift-probe.config.json` (ten sam config co `tonight`) i `--runs <katalog raportów>`. Wywołanie biegnie po zapisie `report.json` i po zwolnieniu locka. Biegnie też, gdy pozycja `drift-probe` ma `could-not-run` albo gdy bieg się zatrzymał (`busy`, `locked`, `user-returned`). Nie biegnie przy `-Trigger epic`, `backlog` i `measure`. Nie biegnie przy odmowie startu (`live-run-off`, linked worktree, złe przełączniki), bo wtedy biegu nie ma. Gdy drzewo biegu znika przed końcem skryptu, builder woła `summary` przed jego usunięciem, ale po zwolnieniu locka, i zapisuje to w planie.
(b) Wynik `summary` nie zmienia kodu wyjścia biegu ani `verdict` w `report.json`. Ostatnia linia stdout zostaje `LIVE-RUN <verdict> <ścieżka>` (AD-22). Linie `summary` idą przed nią albo na stderr (wybór buildera, zapisany w planie). Zdarzenie `summary` w `run.jsonl` ma wynik (`alert`, `toast`) albo błąd. Błąd `summary` (kod różny od 0, brak JSON, limit czasu) daje linię na wyjściu i zdarzenie z błędem, nigdy zmianę werdyktu. Wywołanie ma własny krótki limit czasu (`summary` czyta tylko pliki; builder podaje wartość w planie).
(c) Katalog `--out` to parametr ze szwem (domyślnie `%LOCALAPPDATA%\MediaStation\drift-probe`, jak dziś w CLI). Self-test podaje folder tymczasowy. Żaden test nie pisze do prawdziwego `%LOCALAPPDATA%\MediaStation`.
(d) Szew toastu w CLI: test ma sposób, który zamienia `toastSink` na zapis alertu do pliku (flaga albo zmienna środowiska; wybór buildera, zapisany w planie). Bez niego CLI działa jak dziś. Prawdziwy bieg nigdy go nie podaje. Żaden test nie pokazuje prawdziwego toastu.
Decision (2026-12-23 (auto), Sofia, miejsce wywołania; retro W2 i Open question 2): `summary` biegnie na końcu skryptu biegu, po `finally` z lockiem (w `Invoke-LiveRunStart` albo na końcu `Invoke-LiveRunPipeline`; funkcję wybiera builder). Nie biegnie jako drugi krok akcji zadania w `tools/register-drift-probe-task.ps1`. Powody: (1) self-test skryptu biegu dowodzi wywołania szwem i mutacją, a drugiego kroku akcji nie da się sprawdzić bez rejestracji zadania, której agent nie robi; (2) ręczny bieg `-Trigger probe` też liczy podsumowanie, tak jak `tonight` widzi każdy bieg sondy; (3) akcja zadania zostaje jednym poleceniem (wpis 8: „nic więcej”), a ten wpis nie zmienia pliku wpisu 12. Nowa kolejność w AD-21 i zdanie AD-23 „żaden kod nie woła jeszcze polecenia `summary`” (ARCH ok. :1407) idą do Winstona przez Initiative Leada (retro W2). Ten wpis nie zmienia architektury.
Decision (2026-12-23 (auto), Sofia): risk `high`, bo bez tego wpisu raport sondy nie ma czytelnika i noc `missed` nie powstaje (S1 blokuje werdykt). Kontrola poza kryteriami: plan pokazuje na fałszywym biegu `probe` kolejność zdarzeń w `run.jsonl` (zwolnienie locka przed `summary`) i ostatnią linię stdout.
Pliki: `tools/live-run/start.ps1` albo `tools/live-run/report.ps1`, w razie potrzeby `tools/live-run/probe.ps1` (runner narzędzia), `tools/live-run.ps1` (self-test), `tools/drift-probe-summary.mjs` (+ `.d.mts`) i `tools/drift-probe-summary.test.mjs` (szew toastu), `deferred-work.md` (DW-554 `done` z wynikiem). Wpis nie zmienia `tools/register-drift-probe-task.ps1` (plik wpisu 12), więc wpisy 11 i 12 mogą biec równolegle.

## Requirements

Verify: (1) Self-test z fałszywym szwem `summary` (nazwy przypadków w planie): przy `-Trigger probe` szew jest wołany dokładnie raz, po zapisie `report.json` i po zwolnieniu locka; także przy pozycji `could-not-run` i przy stopie biegu; nigdy przy `epic`, `backlog`, `measure` ani przy odmowie `live-run-off`. (2) Błąd szwu `summary` (kod 1, brak JSON) nie zmienia kodu wyjścia ani `verdict`; ostatnia linia stdout to `LIVE-RUN <verdict> <ścieżka>`; `run.jsonl` ma zdarzenie `summary` z błędem. (3) Przypadek z prawdziwym `tools/drift-probe-summary.mjs` w folderze tymczasowym: katalog raportów z raportem sondy `drift` i z nocą w oknie bez raportu daje `summary.json` z nocą `missed` i `last-alert.txt` z `drift` i `runId`; toast idzie przez szew z (d), a prawdziwy `powershell.exe` z toastem nie startuje. (4) Mutacja: usunięte wywołanie `summary` daje czerwień przypadku (1); plan podaje nazwę przypadku i komunikat asercji. (5) Test Node szwu toastu: z szwem alert idzie do pliku, a `spawn` nie jest wołany; bez szwu istniejące testy przechodzą bez zmiany. (6) DW-554 ma `status: done` i linię wyniku (miejsce wywołania, nazwy przypadków). (7) `tools/live-run.ps1 -SelfTest` PASS w PowerShell 5.1 i 7. (8) Wspólny `verify` epiki (bramka `GATE PASS`, `MAP ... gap=0`).

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
