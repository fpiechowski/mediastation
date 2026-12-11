---
id: 1
type: story
title: "Moduł checków: powód obowiązkowy przy NOT-APPLICABLE i COULD-NOT-RUN oraz wspólny Get-StopReason"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: []
hitl: false
risk: high
tracker_id: "MED-113"
remote: "nimbalyst://MED-113"
tracker_status: backlog
---

# Moduł checków: powód obowiązkowy przy NOT-APPLICABLE i COULD-NOT-RUN oraz wspólny Get-StopReason

## Description

Tracer epiki. Praca (1) z Notes z 2026-12-06; AD-22 („Powód obowiązkowy”). Zamyka część modułową DW-450 i DW-452. W `tools/MediaStation.Checks.psm1`: (a) `Write-StepResult` odrzuca pusty powód przy `NOT-APPLICABLE` i `COULD-NOT-RUN` (dziś odrzuca powód spoza zamkniętej listy `$script:StepReasons`, ale przyjmuje pusty); pusty powód to błąd wywołującego (wyjątek), nie wynik, więc `Get-StepLineProblems` i self-testy go też wykrywają. (b) Nowa funkcja `Get-StopReason` zamienia tekst zatrzymania na parę (wynik, powód z listy): tekst „nie dotyczy” dotyczący maszyny albo człowieka (`no-hardware:<rodzaj>`, `needs-person`) daje `NOT-APPLICABLE`; tekst o zasobie, którego zabrakło (`limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`) daje `COULD-NOT-RUN`; tekst o produkcie, który nie dał tego, na co czekał (brak `pageHello`, brak `cdpConnected`, brak kart w czasie), daje `FAIL`, nie „nie dotyczy”. Builder wyprowadza tabelę z siedmiu istniejących kopii reguły (`check-audio-tiles.ps1`, `check-netflix-dpad/verdict.ps1`, `check-osk-netflix.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `check-smoke.ps1`; lista z DW-452, numery linii mogły się przesunąć) i zapisuje w planie tabelę „tekst → wynik i powód”. Tekst spoza tabeli nie ma domyślnego powodu: daje `FAIL` z komunikatem, nie `NOT-APPLICABLE`. (c) Wspólna funkcja zapisu brakujących kroków po przerwanym biegu (dziś `Write-MissingSteps` w kopiach): krok w toku, który nie dostał tego, na co czekał, dostaje `FAIL`; kroki po nim dostają `COULD-NOT-RUN` z powodem z listy. To ujednolica dwie dawne oceny (3.10: `COULD-NOT-RUN`; 3.11-3.14: `FAIL`) według AD-22. Ten wpis nie zmienia żadnego checku: robią to wpisy 2 i 3. Nie zmienia zamkniętej listy powodów (nowy powód to zmiana AD-22).
Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` (przypadki bramki). Opis reguły powodu w `tools/coverage-map.schema.md` dopisuje wpis 4 (ten sam plik).
Decision (2026-12-11 (auto), Sofia): DW-452 zamyka się tu i we wpisach 2-3 tylko w części „tekst zatrzymania → powód” i „zapis brakujących kroków”. Szew wyniku kroku (6 wzorów) i porządek po biegu (3 wzory) zostają w DW-452 z linią Update, bo AD-22 chce w module tylko mapowania powodu; builder wpisu 3 pisze ten Update.
Recheck przy epic 5: `check-checks-module.ps1` zmienia też ticket 5.2 (DW-470); dopisz przypadki obok jego zmian, nie zmieniaj jego nazw.

## Requirements

Verify: (1) Przypadki bramki: `Write-StepResult` z pustym powodem przy `NOT-APPLICABLE` i `COULD-NOT-RUN` rzuca błąd; z powodem spoza listy rzuca błąd; z powodem z listy drukuje linię, którą `Get-StepLineProblems` przyjmuje. (2) Tabela `Get-StopReason` ma przypadek na każdą parę z planu, w tym ujemny: tekst o produkcie („no pageHello”) daje `FAIL`, nie `NOT-APPLICABLE`; nieznany tekst daje `FAIL`. (3) Wspólna funkcja brakujących kroków: krok w toku `FAIL`, kroki po nim `COULD-NOT-RUN` z powodem z listy. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
