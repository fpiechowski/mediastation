---
id: 28
type: story
title: "Raport bramki: wersja dotnet"
parent: epic-mapa-pokrycia
after: [24]
hitl: false
risk: low
tracker_id: "MED-72"
remote: "nimbalyst://MED-72"
tracker_status: backlog
---

# Raport bramki: wersja dotnet

## Description

Raport bramki wypisuje wersję `dotnet --version` (jedna linia `DOTNET-SDK version=<x>` przed `GATE`; wzór: linia `EDGE version=` w AD-20), bo zielona bramka na innym SDK jest dziś nie do odróżnienia. Skrypt woła `dotnet --version` raz, bez wpływu na kod wyjścia (błąd odczytu to `n/a`). Testy tekstu bramki i jej self-test dostają przypadek. Epic Lead może odrzucić ticket bez budowy.

## Requirements

Verify: (1) Self-test bramki: zaślepka daje linię z wersją, a przy błędzie odczytu `n/a` bez zmiany kodu wyjścia. (2) Pełna bramka: linia stoi przed `GATE PASS` i zgadza się z `dotnet --version`. (3) `dotnet test --filter "Category!=Desktop"` zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
