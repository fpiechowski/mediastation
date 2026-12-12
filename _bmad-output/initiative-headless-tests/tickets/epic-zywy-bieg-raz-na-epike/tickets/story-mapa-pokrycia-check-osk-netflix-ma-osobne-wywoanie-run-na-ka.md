---
id: 5
type: story
title: "Mapa pokrycia: check-osk-netflix ma osobne wywołanie run na każdy scenariusz -Target (DW-449)"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-114"]
hitl: false
risk: low
tracker_id: "MED-116"
remote: "nimbalyst://MED-116"
tracker_status: in-progress
---

# Mapa pokrycia: check-osk-netflix ma osobne wywołanie run na każdy scenariusz -Target (DW-449)

## Description

Praca (2), część danych; AD-22 („Jeden bieg na wywołanie”). Wszystkie pozycje `check-osk-netflix#*` w mapie mają jedno `run` bez parametrów, więc żywy bieg dochodzi tylko do scenariusza `-Target web`. Builder ustala z `Get-OskStepResults` i nagłówka checku, które kroki z `$Steps` należą do którego z trzech scenariuszy (`-Target web`; `-Target foreground`; `-Target foreground -ForegroundApp moonlight`), i ustawia w mapie `run` każdej pozycji: wywołanie jej scenariusza; pozycja kroku wspólnego dla kilku scenariuszy dostaje listę (schemat z wpisu 4). Kroki innych scenariuszy, które check drukuje jako `NOT-APPLICABLE`, nie wpływają na pozycję, bo skrypt ocenia ją tylko z linii wywołań z jej `run` (wpis 6); po wpisie 22 mają one powód `not-selected`, a linia `not-selected` w wywołaniu z `run` pozycji to błąd mapy (wpis 6: `fail`, bez ponowienia), więc `run` każdej pozycji osk ma wybierać jej scenariusz (AD-22). Ten wpis nie zmienia `check-osk-netflix.ps1`. Sprawdza też, że `check-audio-tiles` (DW-436) i `check-home-s10` (DW-441) mają w mapie osobne wartości `run` na tryb, i zapisuje to w planie; ich ocena (jedno wywołanie raz, wywołanie `needsPerson` bez biegu) to wpis 6.
Pliki: `tools/coverage-map.json` (pozycje `check-osk-netflix#*`), w razie potrzeby test mapy.
Recheck przy epic 5: epic 5 zmienia inne pozycje w tym pliku; zmieniaj tylko pozycje osk i scal `master` przed bramką. Liczba pozycji osk (38 na 2026-12-12, wszystkie z `run` `tools/check-osk-netflix.ps1`) jest wskazówką, nie kontraktem. Stan 2026-12-12 potwierdzony: `check-audio-tiles` ma w mapie trzy wartości `run` (bez parametru i `-CrashRecovery`; sprawdź na `master`), `check-home-s10` trzy (bez parametru, `-InjectHome`, `-Restore`).

## Requirements

Verify: (1) Test mapy zielony; w planie lista: pozycja osk → jej `run` (trzy różne wartości, każda użyta). (2) Przypadek ujemny na kopii mapy: pozycja kroku `F1` z `run` scenariusza `web` jest czerwona w teście, który sprawdza zgodność kroku ze scenariuszem (albo, gdy test mapy tego nie umie, test w wpisie 6 na fałszywych liniach). (3) Wspólny `verify` epiki; `MAP covered/live-only/gap` bez zmiany.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
