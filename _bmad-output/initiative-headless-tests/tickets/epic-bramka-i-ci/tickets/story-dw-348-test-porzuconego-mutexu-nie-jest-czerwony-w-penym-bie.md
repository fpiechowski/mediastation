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

## Requirements

Verify: (1) Pełny `dotnet test --filter "Category!=Desktop"` zielony 5 razy z rzędu bez zmiany kodu między biegami (kody wyjścia w planie); to wyjątek od reguły „raz”, bo stabilizacja flaky testu jest celem ticketu. (2) `SingleInstanceTests` osobno 5 z 5 zielone. (3) Test używa unikalnej nazwy mutexu na przypadek i czeka na wątek porzucający (czytanie diffu). (4) `git diff --stat` pokazuje tylko `SingleInstanceTests.cs` i wpis DW-348. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
