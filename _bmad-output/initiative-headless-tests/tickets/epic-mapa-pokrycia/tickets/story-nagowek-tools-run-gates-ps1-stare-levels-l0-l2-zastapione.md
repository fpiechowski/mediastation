---
id: 27
type: story
title: "Nagłówek tools/run-gates.ps1: stare „levels L0-L2” zastąpione"
parent: epic-mapa-pokrycia
after: [24]
hitl: false
risk: low
tracker_id: "MED-71"
remote: "nimbalyst://MED-71"
tracker_status: backlog
---

# Nagłówek tools/run-gates.ps1: stare „levels L0-L2” zastąpione

## Description

Opis skryptu `tools/run-gates.ps1` mówi jeszcze o „levels L0-L2”, a bramka biegnie L0, L1, L2 i L4 (L3 po epic-kontrakt-strony-headless; AD-20). Ticket poprawia nagłówek i komentarze o poziomach tak, by zgadzały się z AD-18 i z listą kroków w tabeli. Sam tekst; kod i zachowanie bez zmian. Epic Lead może odrzucić ticket bez budowy.

## Requirements

Verify: (1) `grep -n "L0-L2" tools/run-gates.ps1` bez trafień. (2) Testy tekstu bramki zielone i nie pilnują starego zdania. (3) `dotnet test --filter "Category!=Desktop"` zielone; bramka zielona.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
