---
id: 11
type: story
title: "DW-405: test odpowiedzi hosta (quit) nie jest czerwony w pełnym biegu"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-36"
remote: "nimbalyst://MED-36"
tracker_status: in-progress
---

# DW-405: test odpowiedzi hosta (quit) nie jest czerwony w pełnym biegu

## Description

Zamyka DW-405 jako stabilizację bramki: `MoonlightHostTests.The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage` (`tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, asercja `Assert.All` w okolicy linii 781) bywa czerwony w pełnym `dotnet test`: oczekuje `12:00:00.0`, a dostaje `12:00:00.1`, bo zegar testu przesuwa się o 0,1 s. Poprawka tylko w teście (wg DW-405): test czeka na stan zegara testowego albo asercja bierze czas z jednego odczytu. Kod produktu zostaje bez zmian, chyba że plan pokaże wyścig w produkcji; wtedy plan to nazywa i zawęża poprawkę do minimum. Ticket zapisuje ustaloną przyczynę w DW-405 wg konwencji `deferred-work.md` (linia `Update <data> (auto), <kto>, ran on <maszyna>`).
Decision (2026-12-02 (auto), Sofia): ticket stoi obok ticketu 3 (DW-348) i przed skryptem bramki, bo bramka z `GATE FAIL` na każdą czerwień dałaby przez ten test losowy wynik. Id 11 to następny wolny; kolejność budowy daje miejsce w tabeli (po tickecie 3), a ticket 4 czeka na 11. Test nie ma cechy `Desktop`: nie otwiera okna ani nie bierze foregroundu.

## Requirements

Verify: (1) Pełny `dotnet test --filter "Category!=Desktop"` zielony 5 razy z rzędu bez zmiany kodu między biegami (kody wyjścia w planie); to wyjątek od reguły „raz”, tak jak w tickecie 3, bo stabilizacja flaky testu jest celem ticketu. (2) `MoonlightHostTests` osobno 5 z 5 zielone. (3) Asercja nie zależy od chwili odczytu zegara testu: czeka na stan zegara albo bierze czas z jednego odczytu (czytanie diffu). (4) `git diff --stat` pokazuje tylko `MoonlightHostTests.cs` i wpis DW-405 (plus plan); `src/` bez zmian, chyba że plan nazwał wyścig w produkcji. (5) DW-405 ma zapisaną przyczynę. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
