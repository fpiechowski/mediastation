---
id: 5
type: story
title: "install.ps1 na małym zip: dobra instalacja, druga instalacja, bez -DataRoot, naprawa install.json"
parent: epic-luki-mapy
covers: [R2]
after: []
hitl: false
risk: medium
tracker_id: "MED-98"
remote: "nimbalyst://MED-98"
tracker_status: in-progress
---

# install.ps1 na małym zip: dobra instalacja, druga instalacja, bez -DataRoot, naprawa install.json

## Description

Zamyka luki `check-install#2`, `check-install#3`, `check-hotfix-driver#2`, `check-update#2`, `check-supervise#2` i `check-supervise#6` jednym testem harnessu `tools/install.ps1` (xUnit uruchamia skrypt na małym zip z pustym `MediaStation.exe`-zaślepką i z zaślepką rejestracji zadania, bez Task Scheduler): (a) dobra instalacja z `-DataRoot`: folder wersji, `install.json` z `dataRoot`, cztery foldery danych w korzeniu danych i żaden w folderze wersji; (b) druga instalacja tej samej wersji (już zainstalowana, exe zachowany) i instalacja bez `-DataRoot` (`install.json` bez `dataRoot`, foldery w domyślnym korzeniu danych); (c) instalacja nad zainstalowaną wersją naprawia zły `install.json`. Kształt zadania (zadanie, wynik 10) wymaga prawdziwego Task Scheduler i zostaje `live-only` z powodem AD-18, jeśli pozycja go obejmuje. Zaślepka rejestracji zadania: `install.ps1` woła wprost `New-ScheduledTask*` i `Register-ScheduledTask`, więc skrypt testu definiuje funkcje o tych nazwach (mają pierwszeństwo przed cmdletami) i potem woła `install.ps1` przez `&`; zmiana skryptu nie jest potrzebna. Gdyby jednak była, to najmniejszy szew bez zmiany działania instalacji. Bez `-DataRoot` skrypt pisze do `%LOCALAPPDATA%\MediaStation`, więc test uruchamia go z `LOCALAPPDATA` procesu potomnego ustawionym na folder tymczasowy i podaje `-InstallRoot` w tym folderze.
Pliki: nowy plik testów w `tests/MediaStation.Core.Tests/`, `tools/coverage-map.json`, w razie potrzeby `tools/install.ps1`.
Decision (2026-12-06 (auto), Sofia): jeden ticket, bo sześć luk to jeden harness i jedna zaślepka; jeśli plan nie mieści go w jednej sesji, Epic Lead dzieli go po trzech przypadkach (a), (b), (c) i dopisuje wpis (następny `next_id`). Korzeń danych testu to folder tymczasowy, nie prawdziwy `%LOCALAPPDATA%`.
Decision (2026-12-11 (auto), Sofia): ticket nie ma wspólnego pliku z ticketem 2 i nie potrzebuje pomocnika z ticketu 1, więc biegnie obok ticketu 2, przed tracerem.

## Requirements

Verify: (1) Testy (a), (b), (c) zielone, każdy z asercją na pliki i foldery (nie tylko na kod wyjścia). (2) Test nie zmienia prawdziwego `%LOCALAPPDATA%\MediaStation` ani rejestru zadań (asercja: korzeń danych i zaślepka w folderze tymczasowym). (3) Wspólny `verify` ticketów 1 i 3-6.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
