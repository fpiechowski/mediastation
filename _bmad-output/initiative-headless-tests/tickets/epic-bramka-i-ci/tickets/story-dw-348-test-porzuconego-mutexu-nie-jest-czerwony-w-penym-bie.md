---
id: 3
type: story
title: "DW-348: test porzuconego mutexu nie jest czerwony w pełnym biegu"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-28"
remote: "nimbalyst://MED-28"
tracker_status: backlog
---

# DW-348: test porzuconego mutexu nie jest czerwony w pełnym biegu

## Description

Zamyka DW-348 jako stabilizację bramki: `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` (`tests/MediaStation.App.Tests/SingleInstanceTests.cs`) bywa czerwony w pełnym `dotnet test`, choć osobno przechodzi. Poprawka tylko w teście (wg DW-348): unikalna nazwa mutexu na test i jawne czekanie na koniec wątku, który porzuca mutex, przed asercją. `src/MediaStation.App/SingleInstance.cs` zostaje bez zmian, chyba że plan pokaże, że test nie może zastąpić nazwy z produkcji; wtedy wstrzyknięcie nazwy przez istniejący punkt rozszerzenia, nie nowa funkcja. Ticket zapisuje ustaloną przyczynę w DW-348 wg konwencji `deferred-work.md`.
Decision (2026-12-02 (auto), Sofia): ticket stoi przed skryptem bramki, bo bramka z niestabilnym testem daje losowy `GATE FAIL`. Test nie ma cechy `Desktop`: nie otwiera okna ani nie bierze foregroundu.
Decision (2026-12-02 (auto), Epic Lead): przyjęto poprawkę ticketu 2.3 na dowodzie `SingleInstanceTests` (5 z 5 pełnych biegów i 5 z 5 osobnych zielone, commit eb72758). Pełny bieg padł 2 razy z 5 na innych testach: `NativeAppHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (DW-395, bieg 3) i `SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback` (DW-406, bieg 5). Punkt (1) jest zawężony do `SingleInstanceTests`; stabilizacja tych dwóch testów to ticket 12.

## Requirements

Verify: (1) Pełny `dotnet test --filter "Category!=Desktop"` biegnie 5 razy z rzędu bez zmiany kodu między biegami (kody wyjścia w planie); to wyjątek od reguły „raz”, bo stabilizacja flaky testu jest celem ticketu. Żaden z 5 biegów nie jest czerwony przez `SingleInstanceTests`; inne czerwone testy są nazwane i śledzone we własnych wpisach DW (DW-395, DW-406) i w tickecie 12. (2) `SingleInstanceTests` osobno 5 z 5 zielone. (3) Test używa unikalnej nazwy mutexu na przypadek i czeka na wątek porzucający (czytanie diffu). (4) `git diff --stat` pokazuje tylko `SingleInstanceTests.cs` i wpis DW-348. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
