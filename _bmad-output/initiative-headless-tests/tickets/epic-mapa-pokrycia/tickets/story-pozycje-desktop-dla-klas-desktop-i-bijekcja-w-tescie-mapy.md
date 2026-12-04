---
id: 20
type: story
title: "Pozycje desktop: dla klas Desktop i bijekcja w teście mapy"
parent: epic-mapa-pokrycia
covers: [R1]
after: [19]
hitl: false
risk: medium
tracker_id: "MED-64"
remote: "nimbalyst://MED-64"
tracker_status: backlog
---

# Pozycje desktop: dla klas Desktop i bijekcja w teście mapy

## Description

Dla każdej klasy z `[Trait("Category", "Desktop")]` w `tests/MediaStation.App.Tests` (dziś 10 plików: `ForegroundTextSinkNotepadTests`, `InputHubPointerProbeTests`, `OskKeyShapeTests`, `OskWindowCornerClickTests`, `OskWindowCornerHoverTests`, `OskWindowHarnessTests`, `OskWindowHintTests`, `OskWindowHitTestTests`, `OskWindowPlacementTests`, `WindowManagerProbeHarnessTests`; plan potwierdza listę poleceniem `dotnet test --list-tests --filter "Category=Desktop"`) powstaje pozycja `desktop:<pełna nazwa klasy>` w mapie, ze statusem `covered` (jeśli logikę pokrywa test bez pulpitu), `live-only` z powodem albo `gap` z właścicielem i powodem. Test mapy dostaje bijekcję: każda klasa `Desktop` ma pozycję, a każda pozycja `desktop:` ma klasę. Listę klas bierze z kodu źródłowego (atrybut), nie z ręcznej listy w teście, tak jak strażnik `DesktopTraitGuardTests`. Nowa klasa `Desktop` bez pozycji daje czerwoną bramkę (AD-20: wzrost `desktopExcluded` to decyzja Epic Leada w `Notes`).
Pozycja `desktop:check-checks-module#<przypadek>` należy do ticketu 21.

## Requirements

Verify: (1) Przypadki ujemne na kopii mapy i na źródle w pamięci: klasa `Desktop` bez pozycji daje FAIL z nazwą klasy; pozycja `desktop:` bez klasy daje FAIL. (2) Mapa repo: 10 pozycji `desktop:` (liczba potwierdzona listą testów), każda ze statusem. (3) `dotnet test --filter "Category!=Desktop"` zielone, testów `Desktop` nie uruchamia; bramka zielona z linią `MAP`. Pozycje żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
