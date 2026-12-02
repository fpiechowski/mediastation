---
id: 2
type: story
title: "Strażnik L0: klasa testu z API pulpitu ma cechę Desktop"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-27"
remote: "nimbalyst://MED-27"
tracker_status: backlog
---

# Strażnik L0: klasa testu z API pulpitu ma cechę Desktop

## Description

Wprowadza strażnika L0 z AD-20: test w `tests/MediaStation.Core.Tests` (wzór: `ReleaseWorkflowTests`, czyta pliki źródłowe) przegląda pliki `tests/MediaStation.App.Tests/*.cs` i pada, gdy plik używa API z zamkniętej listy (`SendInput`, `keybd_event`, `SetForegroundWindow`, `SetWindowsHookEx`, pokazanie okna, `notepad`), a jego klasa testowa nie ma `[Trait("Category", "Desktop")]`. Drugi warunek: `Assert.Skip*` (pominięcie w czasie biegu) wolno tylko w klasie z tą cechą. Komunikat porażki nazywa plik i klasę. Dziś cecha stoi na 10 klasach (DW-344), więc strażnik ma od razu przejść; lista API jest w jednej stałej w teście. Pomiar DW-301 (`MEDIASTATION_DW301_RUNS`) dostaje `Explicit = true` tylko wtedy, gdy jest w `ForegroundTextSinkNotepadTests` i jeszcze go nie ma.
Decision (2026-12-02 (auto), Sofia): strażnik leży w Core.Tests (L1, bez pulpitu), nie w App.Tests, bo test pilnujący cechy `Desktop` sam jej nie może potrzebować i musi biec w bramce.
Dowód, że strażnik łapie wadę, to test na źródle w pamięci (łańcuch z `SendInput` bez cechy daje porażkę), nie test projektu, który się nie kompiluje.

## Requirements

Verify: (1) `dotnet test --filter "Category!=Desktop"` zielone, strażnik wśród wykonanych testów. (2) Test strażnika na łańcuchu źródła: klasa z `SendInput` bez cechy daje porażkę z nazwą klasy w komunikacie; ta sama klasa z cechą przechodzi; `Assert.Skip` w klasie bez cechy daje porażkę. (3) Strażnik przechodzi na obecnych plikach App.Tests (10 klas z cechą). (4) Plan zapisuje nazwy testów i komunikaty asercji. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
