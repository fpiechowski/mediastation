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
tracker_status: in-progress
---

# Moduł checków: powód obowiązkowy przy NOT-APPLICABLE i COULD-NOT-RUN oraz wspólny Get-StopReason

## Description

Tracer epiki. Praca (1) z Notes z 2026-12-06; AD-22 („Powód obowiązkowy”). Zamyka część modułową DW-450 i DW-452. W `tools/MediaStation.Checks.psm1`: (a) Odrzucenie pustego powodu przy `NOT-APPLICABLE` i `COULD-NOT-RUN` jest trybem do włączenia, domyślnie WYŁĄCZONYM (stan 2026-12-12: `Get-StepFieldProblems` odrzuca powód spoza listy `$script:StepReasons` (`limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `needs-person`, plus `no-hardware:<rodzaj>`), ale przyjmuje pusty). Tryb to ustawienie modułu (np. `$script:StepReasonRequired`, domyślnie `$false`) i przełącznik `-RequireReason` na `Write-StepResult`, `Get-StepFieldProblems` i `Get-StepLineProblems`; builder wybiera nazwy i zapisuje je w planie. Gdy tryb jest włączony, pusty powód to błąd wywołującego (wyjątek w `Write-StepResult`, problem w `Get-StepLineProblems`), nie wynik, więc self-testy go też wykrywają. Gdy jest wyłączony, `Write-StepResult` drukuje `STEP <id> NOT-APPLICABLE` bez powodu jak dziś, bo wiele checków i przypiętych przypadków bramki tak drukuje i bramka musi zostać zielona. Domyślnie włącza tryb wpis 22, który usuwa ostatnie puste powody. `Get-StopReason` i wspólna funkcja brakujących kroków zawsze podają powód z listy, w obu trybach. (b) Nowa funkcja `Get-StopReason` zamienia tekst zatrzymania na parę (wynik, powód z listy): tekst „nie dotyczy” dotyczący maszyny albo człowieka (`no-hardware:<rodzaj>`, `needs-person`) daje `NOT-APPLICABLE`; tekst o zasobie, którego zabrakło (`limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`) daje `COULD-NOT-RUN`; tekst o produkcie, który nie dał tego, na co czekał (brak `pageHello`, brak `cdpConnected`, brak kart w czasie), daje `FAIL`, nie „nie dotyczy”. Builder wyprowadza tabelę z siedmiu istniejących kopii reguły (`check-audio-tiles.ps1`, `check-netflix-dpad/verdict.ps1`, `check-osk-netflix.ps1`, `check-netflix-pause.ps1`, `check-netflix-playback.ps1`, `check-netflix-screens.ps1`, `check-smoke.ps1`; lista z DW-452, numery linii mogły się przesunąć) i zapisuje w planie tabelę „tekst → wynik i powód”. Tekst spoza tabeli nie ma domyślnego powodu: daje `FAIL` z komunikatem, nie `NOT-APPLICABLE`. (c) Wspólna funkcja zapisu brakujących kroków po przerwanym biegu (dziś `Write-MissingSteps` w kopiach: dziewięć checków, m.in. osiem browserhosta i `check-release-package`; siedem checków z DW-452 ma własne wersje): krok w toku, który nie dostał tego, na co czekał, dostaje `FAIL`; kroki po nim dostają `COULD-NOT-RUN` z powodem z listy. To ujednolica dwie dawne oceny (3.10: `COULD-NOT-RUN`; 3.11-3.14: `FAIL`) według AD-22. Ten wpis nie zmienia żadnego checku: robią to wpisy 2, 3 i 22. Nie zmienia zamkniętej listy powodów (nowy powód to zmiana AD-22). Decyzja (2026-12-12 (auto), Sofia): kopie `Write-MissingSteps` w checkach browserhosta i `check-release-package` zostają; zastępuje je później ten, kto je dotyka (Update w DW-452 pisze builder wpisu 3).
Pliki: `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` (przypadki bramki). Opis reguły powodu w `tools/coverage-map.schema.md` dopisuje wpis 4 (ten sam plik).
Decision (2026-12-11 (auto), Sofia): DW-452 zamyka się tu i we wpisach 2-3 tylko w części „tekst zatrzymania → powód” i „zapis brakujących kroków”. Szew wyniku kroku (6 wzorów) i porządek po biegu (3 wzory) zostają w DW-452 z linią Update, bo AD-22 chce w module tylko mapowania powodu; builder wpisu 3 pisze ten Update.
Recheck (epic 5 scalona): `check-checks-module.ps1` zmieniły 5.2, 5.5, 5.7 i 5.10 (DW-470, DW-486: lint 5.7 ma krawędzie bez pokrycia); dopisz przypadki obok, nie zmieniaj ich nazw ani liczby.
Decision (2026-12-12 (auto), Epic Lead i Sofia, podział 6.1 po zatrzymaniu planu: trasa B plus C): praca (a) wchodzi jako tryb wyłączony domyślnie, bo włączona domyślnie czerwieni bramkę (wiele checków i przypiętych przypadków drukuje te wyniki bez powodu, a wpis nie zmienia checków). Ostatnie puste powody usuwa nowy wpis 22, który potem włącza tryb domyślnie. Powód kroku scenariusza, który nie biegnie, i teksty bez powodu rozstrzyga wpis 22 (zob. jego opis). Powód `not-selected` dodaje wpis 22 (AD-22, 2026-12-12): wpis 1 listy `$script:StepReasons` nie rusza, a żaden jego przypadek nie przypina listy dosłownie.

## Requirements

Verify: (1) Przypadki bramki w obu trybach. Tryb włączony (`-RequireReason` albo ustawienie modułu): `Write-StepResult` z pustym powodem przy `NOT-APPLICABLE` i `COULD-NOT-RUN` rzuca błąd; z powodem spoza listy rzuca błąd; z powodem z listy drukuje linię, którą `Get-StepLineProblems` przyjmuje; ta sama funkcja z linią bez powodu zgłasza problem. Tryb domyślny (wyłączony): `Write-StepResult` z pustym powodem drukuje `STEP <id> NOT-APPLICABLE` jak dziś, a `Get-StepLineProblems` przyjmuje taką linię; powód spoza listy rzuca błąd w obu trybach. Domyślna wartość trybu to wyłączony (przypadek ją pinuje; 22 ją zmienia). (2) Tabela `Get-StopReason` ma przypadek na każdą parę z planu, w tym ujemny: tekst o produkcie („no pageHello”) daje `FAIL`, nie `NOT-APPLICABLE`; nieznany tekst daje `FAIL`. (3) Wspólna funkcja brakujących kroków: krok w toku `FAIL`, kroki po nim `COULD-NOT-RUN` z powodem z listy. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
