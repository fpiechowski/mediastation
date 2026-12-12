---
id: 15
type: story
title: "Skrypt biegu: wynik L5 z TRX (Category=Desktop) i z linii CASE; brak testu daje could-not-run"
parent: epic-zywy-bieg-raz-na-epike
covers: [R5]
after: ["MED-120", "MED-126"]
hitl: false
risk: high
tracker_id: "MED-127"
remote: "nimbalyst://MED-127"
tracker_status: backlog
---

# Skrypt biegu: wynik L5 z TRX (Category=Desktop) i z linii CASE; brak testu daje could-not-run

## Description

Done when 5; AD-22 („Żywy bieg epiki”); DW-442. W `tools/live-run.ps1`: (a) pozycję `desktop:<klasa>` skrypt ocenia z TRX biegu `dotnet test --filter "Category=Desktop"` (nazwa z elementu `TestMethod`: `className` + `.` + `name`, nie z `testName`; każdy test klasy i każdy wiersz teorii ma `Passed`); (b) pozycję `desktop:check-checks-module#<przypadek>` z linii `CASE` biegu `check-checks-module.ps1 -DesktopOnly` (wynik `PASS` w tej edycji; edycja 5.1 i 7 zgodnie z regułą bramki: builder wybiera jedną edycję biegu i zapisuje powód); (c) żaden z nich nie czeka na linię `STEP`; (d) brak testu klasy w TRX albo brak przypadku w liniach `CASE` daje `could-not-run` z powodem `no-test` (albo innym z listy; builder dodaje powód razem z AD-22 albo użyje `no-step-line`, decyzja w planie), nigdy `pass`; (e) DW-442: klasa z TRX biegu `Category=Desktop`, która nie ma pozycji `desktop:` w mapie, daje `fail` tej klasie (tańsze domknięcie z DW-442; czytnik klas testu mapy zostaje bez zmian). Uruchomienie `dotnet test` i `-DesktopOnly` to szew (polecenie podstawiane w teście); w teście nie biegnie żadne prawdziwe polecenie ani okno.
Pliki: `tools/live-run.ps1` (i plik funkcji), `deferred-work.md` (DW-442).
Recheck (epic 5 scalona): lista pozycji `desktop:` w mapie na swoim `master` (18 na 2026-12-12); test czyta fałszywy TRX i fałszywą mapę.

## Requirements

Verify: (1) Przypadki na fałszywych TRX (obie postaci: zwykły test, teoria z wierszami) i fałszywych liniach `CASE`: wszystko `Passed` daje `pass`; jeden wiersz teorii `Failed` daje `fail`; brak klasy w TRX daje `could-not-run`, nie `pass`; brak przypadku w `CASE` daje `could-not-run`; klasa w TRX bez pozycji w mapie daje `fail` (DW-442). (2) Przypadek ujemny: skrypt, który przy braku testu daje `pass`, jest czerwony w teście. (3) DW-442 zamknięty z wynikiem. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike.md
