---
id: 13
type: story
title: "MoonlightQuitLoopTests czekają na wpis quit (wyścig DW-405)"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-38"
remote: "nimbalyst://MED-38"
tracker_status: backlog
---

# MoonlightQuitLoopTests czekają na wpis quit (wyścig DW-405)

## Description

Zamyka DW-414 (retro D15, T5). Test `MoonlightQuitLoopTests.An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second` był czerwony w pełnej bramce na `master` (`ced37ca`): `stopped after 00:00:01.6000000` wobec granicy `< 1.6 s` (`tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs:114`). Przyczyna ta sama co w DW-405: test woła `AdvanceUntil` zaraz po `CloseApp`, zanim wątek `Stop` odczyta czas startu `quit`, więc zegar testu ucieka o 0,1 s na krok. Ticket 2.11 naprawił tylko `MoonlightHostTests`. Zakres: każdy z czterech testów klasy (linie 38, 62, 86, 111) czeka na wpis `moonlightQuit` (`rig.WaitLog`) przed `AdvanceUntil`, jak w `2e3024d`; asercje bez luzowania; `src/` bez zmian, chyba że plan wskaże wyścig w produkcji. Plan szuka tego kształtu (`AdvanceUntil` zaraz po `CloseApp` bez `WaitLog`) także w innych klasach Moonlight i zapisuje wynik `grep`; znalezione trafienia tej samej klasy naprawia tu, a inne wpisuje do DW. Test nie ma cechy `Desktop`.
Pliki, które ticket edytuje: `tests/MediaStation.Core.Tests/MoonlightQuitLoopTests.cs` (ewentualnie inne pliki testów Moonlight z trafieniem `grep`, ale nie `MoonlightHostTests.cs`: ten należy do ticketu 15) i wpis DW-414 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (tylko ten wpis; status i `Update`). Wpis DW-414 już istnieje (dopisała go Sofia); nie zmienia numeracji.
Decision (2026-12-03 (auto), Sofia): ticket jest pierwszy w remediacji, bo bez niego `master` nie ma zielonej bramki, a odbiór U1 (pierwszy bieg `ci.yml`) mógłby być losowo czerwony. Id 13 to następny wolny; `after` puste.

## Requirements

Verify: (1) `MoonlightQuitLoopTests` osobno 5 z 5 zielone (kody wyjścia w planie), bez zmiany kodu między biegami. (2) Czerwona asercja przed poprawką: plan zapisuje nazwę testu i komunikat (`stopped after 00:00:01.6000000` albo odpowiednik), na bazie, nie błąd kompilacji. (3) Pełna bramka `pwsh -NoProfile -File tools/run-gates.ps1` kończy się `GATE PASS`, `failed=0 skipped=0`; to jedyny pełny bieg, bez powtarzania po czerwieni. (4) `git diff --stat` pokazuje tylko pliki testów Moonlight, `deferred-work.md` (DW-414) i plan; `src/` bez zmian, chyba że plan nazwał błąd produktu. (5) Wynik `grep` kształtu `AdvanceUntil` po `CloseApp` bez `WaitLog` w testach Moonlight jest w planie. (6) DW-414 ma status `done` z datą i `Update`. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
