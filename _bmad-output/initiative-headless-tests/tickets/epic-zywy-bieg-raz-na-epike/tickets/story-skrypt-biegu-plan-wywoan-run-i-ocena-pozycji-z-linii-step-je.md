---
id: 6
type: story
title: "Skrypt biegu: plan wywołań run i ocena pozycji z linii STEP (jedno wywołanie raz, powód obowiązkowy)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R4, R5]
after: ["MED-113", "MED-117", "MED-114", "MED-116", "MED-147"]
hitl: false
risk: high
tracker_id: "MED-118"
remote: "nimbalyst://MED-118"
tracker_status: backlog
---

# Skrypt biegu: plan wywołań run i ocena pozycji z linii STEP (jedno wywołanie raz, powód obowiązkowy)

## Description

Praca (3); AD-22 („Jeden bieg na wywołanie”, „Powód obowiązkowy”, L7); DW-436, DW-441, DW-449, DW-432, DW-437. Tworzy `tools/live-run.ps1` jako szkielet z `-SelfTest` i czystymi funkcjami (w skrypcie albo w pliku obok, jak `tools/check-netflix-dpad/verdict.ps1`), na fałszywych faktach: (a) plan: z mapy powstaje lista wywołań `run` (każde najwyżej raz na bieg), w kolejności mapy; do planu trafia wywołanie, którego co najmniej jedna pozycja jest `live-only` albo `gap` (a pozycje `covered` tego wywołania ocenia się tak samo, bez względu na status: FAIL `covered` to FAIL biegu); wywołanie, którego wszystkie pozycje mają `needsPerson`, nie biegnie, a jego pozycje dostają `not-applicable` z powodem `needs-person` (DW-441: `check-home-s10` bez parametru); (b) ocena pozycji tylko z linii `STEP` wywołań z jej `run`, lista daje wynik najgorszy (`fail`, potem `could-not-run`, potem `not-applicable`, potem `pass`); (c) brak linii kroku daje `could-not-run` z powodem `no-step-line`; (d) linia `NOT-APPLICABLE` albo `COULD-NOT-RUN` bez powodu daje `fail` z powodem `no-reason` i nie jest ponawiana (to błąd checku); (e) pole `excluded` w tym wpisie jeszcze nie działa (wpis 7); (f) `not-selected` (AD-22, 2026-12-12 (auto), Winston): skrypt czyta tylko linie wywołań z `run` pozycji i nie ocenia pozycji z linii `not-selected` spoza jej `run`; gdy wywołanie z `run` pozycji daje jej krokowi `not-selected`, to błąd mapy (`run` nie wybiera trybu kroku): wynik `fail` z powodem `not-selected`, bez ponowienia (ponowienie AD-21 go nie dotyczy), a ticket naprawczy poprawia `run`. `not-selected` nie zmienia `status` pozycji, nie jest jej `reason` i nie zamyka luki (R2); w `report.json` nigdy nie jest wynikiem `not-applicable`. Decyzje (auto): DW-432 (pięć checków browserhosta biegnie raz osobno i raz jako fazy `check-browserhost-e2e`): skrypt traktuje je jako osobne wywołania (reguła AD-22), duplikat jest przyjęty na pierwsze biegi, a czas zmierzy pierwszy bieg; DW-432 dostaje Update z tą decyzją. DW-437 (`check-netflix-preflight` pyta o odtwarzanie): tabela dodatkowych argumentów skryptu (np. w `tools/live-run.config.json`; nazwa i miejsce do wyboru buildera) dopisuje `-NonInteractive`; krok `sound` jest wtedy `NOT-APPLICABLE needs-person` i skrypt czyta tylko linie `STEP` (kod wyjścia 1 checku nie wpływa na wynik pozycji). Nie wykonuje żadnego checku w teście: fałszywy check to mały skrypt, który drukuje zadane linie `STEP`.
Pliki: nowe `tools/live-run.ps1` (+ plik funkcji obok), `tools/run-all-check-selftests.ps1` (wykrycie `live-run.ps1` po nazwie, zob. wspólny zakres), w razie potrzeby `tools/live-run.config.json`, `deferred-work.md` (Update w DW-432, DW-436, DW-437, DW-441).
Recheck (epic 5 scalona): `gap=0`, więc plan biegu pochodzi z pozycji `live-only` (252 na 2026-12-12; pozycja `covered` nie ma `run`, a jej krok ocenia się z linii wywołania tego samego checku, AD-22 „Żywy bieg”). Pozycje i wartości `run` w mapie czytaj na swoim `master`; testy czytają fałszywą kopię mapy, nie żywy plik.

## Requirements

Verify: (1) `tools/live-run.ps1 -SelfTest` zielony w obu edycjach i wykryty przez krok `selftests` bramki (przez rozszerzone `Get-SelfTestChecks`; przypadek ujemny: `live-run.ps1` bez `[switch]$SelfTest` jest czerwony). (2) Przypadki na fałszywych liniach: wywołanie biegnie raz mimo kilku pozycji; lista `run` z wynikiem najgorszym z dwóch wywołań; wywołanie `needsPerson` nie biegnie (`not-applicable needs-person`); `NOT-APPLICABLE` bez powodu daje `fail no-reason` i nie jest ponawiane; brak linii `STEP` daje `could-not-run no-step-line`; linie kroku z wywołania spoza `run` pozycji są pominięte; linia `not-selected` w wywołaniu z `run` pozycji daje `fail` z powodem `not-selected` bez ponowienia (przypadek bramki na fałszywym wyniku), a linia `not-selected` spoza `run` pozycji nie wpływa na pozycję; wynik pozycji `covered` z takim błędem nie zmienia jej `status`; `-NonInteractive` dopisany do `check-netflix-preflight`. (3) Przypadki ujemne: usunięcie reguły `no-reason`, reguły „najgorszy z listy” albo reguły `not-selected` daje czerwień. (4) DW-436, DW-441, DW-449 i DW-432 mają Update z wynikiem; DW-436, DW-441 i DW-449 zamknięte po wpisach 5 i 6. (5) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
