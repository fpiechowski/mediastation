---
id: 15
type: story
title: "Deterministyczny test sondy Moonlight (A_probe_racing_a_start)"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-40"
remote: "nimbalyst://MED-40"
tracker_status: backlog
---

# Deterministyczny test sondy Moonlight (A_probe_racing_a_start)

## Description

Zamyka DW-415 (retro D4, T2). `MoonlightHostTests.A_probe_racing_a_start_gives_one_session_and_no_process_start` (`tests/MediaStation.Core.Tests/MoonlightHostTests.cs:1634-1661`) nadal zależy od czasu (`Task.Delay(20)`, `Stop` po wyścigu) i był czerwony w merge checku ticketu 2.2 oraz w biegu 3 z 5 ticketu 2.11 (`The start did not complete.`, linia 1647). Ticket 2.12 przepisał tylko wersję Native (`NativeAppHostTests.cs:699-756`) i dodał deterministyczny test z `BlockFirstImagePaths`; poprawka produktu `424e2e0` leży we wspólnym `ProcessAppHost<TSession>`. Zakres: test Moonlight jak w 2.12 dla Native: bez `Task.Delay`, wariant z `BlockFirstImagePaths`, bez `Stop` po wyścigu (DW-408 zostaje otwarty). `src/` bez zmian, chyba że plan wskaże wyścig w produkcji.
Pliki, które ticket edytuje: `tests/MediaStation.Core.Tests/MoonlightHostTests.cs` i wpis DW-415 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (tylko ten wpis; status i `Update`). Nie edytuje `MoonlightQuitLoopTests.cs` (ticket 13) ani wspólnego pomocnika testów (rig); jeśli plan musi zmienić pomocnika, który zmienia też ticket 13, ten ticket czeka na jego merge i plan to zapisuje.
Decision (2026-12-03 (auto), Sofia): ticket niezależny od 13 i 14 (inne pliki); wpis DW-415 dopisała Sofia z retro, więc ticket go tylko zamyka. Kolejność budowy: po tickecie 14, żeby bramka biegła na zielonym `master`.

## Requirements

Verify: (1) Klasa `MoonlightHostTests` 5 z 5 zielona (kody wyjścia w planie), bez zmiany kodu między biegami; pełny `dotnet test --filter "Category!=Desktop"` 5 z 5 z kodem 0 (wyjątek od reguły „raz”: stabilizacja flaky testu jest celem ticketu). (2) Nowy test nie zawiera `Task.Delay` ani `Stop` po wyścigu; czeka na stan (czytanie diffu). (3) Czerwona asercja na starej logice: test z `BlockFirstImagePaths` pada na bazie bez poprawki produktu `424e2e0` (cofnięcie jej w kopii roboczej bez commitu) z komunikatem zapisanym w planie, albo plan podaje, dlaczego tego nie da się zrobić, i pokazuje test przez istniejący interfejs. (4) `git diff --stat`: tylko `MoonlightHostTests.cs`, `deferred-work.md` (DW-415) i plan; `src/` bez zmian, chyba że plan nazwał błąd produktu. (5) DW-415 ma status `done` z datą i `Update`. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
