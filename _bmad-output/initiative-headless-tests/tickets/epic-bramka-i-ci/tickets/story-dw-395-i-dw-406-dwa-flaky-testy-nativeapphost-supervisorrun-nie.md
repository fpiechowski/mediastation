---
id: 12
type: story
title: "DW-395 i DW-406: dwa flaky testy (NativeAppHost, SupervisorRun) nie są czerwone w pełnym biegu"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-37"
remote: "nimbalyst://MED-37"
tracker_status: in-progress
---

# DW-395 i DW-406: dwa flaky testy (NativeAppHost, SupervisorRun) nie są czerwone w pełnym biegu

## Description

Zamyka DW-395 i DW-406 jako stabilizację bramki. Dwa testy bywają czerwone w pełnym `dotnet test`, choć osobno przechodzą: `NativeAppHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (`tests/MediaStation.Core.Tests/NativeAppHostTests.cs`; DW-395: sonda adopcji wygrywa z poleceniem startu, `CommandFailed Unexpected` zamiast `CommandCompleted`) i `SupervisorRunTests.A_wrong_file_is_unreadable_at_once_and_three_failed_starts_give_only_the_backoff_and_no_rollback` (`SupervisorRunProbationFileTests.cs:483`; DW-406, wykryty w biegu 5 ticketu 2.3). Poprawka tylko w testach: deterministyczne zsynchronizowanie wyścigu (czekanie na stan, nie na czas), bez zmiany kodu produktu. Jeśli plan pokaże, że `Unexpected` przy adopcji w trakcie startu to błąd kodu (DW-395 dopuszcza taką ocenę), plan to nazywa, zawęża poprawkę do minimum i zapisuje wniosek w DW. Ticket zapisuje ustaloną przyczynę obu testów w DW-395 i DW-406 wg konwencji `deferred-work.md`.
Decision (2026-12-02 (auto), Epic Lead i Sofia): ticket powstał, bo ticket 3 (DW-348) przyjęto na dowodzie `SingleInstanceTests`, a jego pełny bieg 5 razy padł 2 razy na tych dwóch testach (bieg 3 i bieg 5). Stoi przed skryptem bramki (ticket 4), bo bramka z `GATE FAIL` na każdą czerwień dałaby przez nie losowy wynik. Testy nie mają cechy `Desktop`.

## Requirements

Verify: (1) Pełny `dotnet test --filter "Category!=Desktop"` zielony 5 razy z rzędu bez zmiany kodu między biegami (kody wyjścia w planie); to wyjątek od reguły „raz”, bo stabilizacja flaky testów jest celem ticketu. (2) Oba testy osobno 5 z 5 zielone (klasy `NativeAppHostTests` i `SupervisorRunTests`). (3) Żaden z dwóch testów nie zależy od kolejności wątków ani od czasu: czeka na stan (czytanie diffu). (4) `git diff --stat` pokazuje tylko pliki testów i wpisy DW-395 i DW-406 (plus plan); `src/` bez zmian, chyba że plan nazwał błąd w produkcji. (5) DW-395 i DW-406 mają zapisaną przyczynę. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
