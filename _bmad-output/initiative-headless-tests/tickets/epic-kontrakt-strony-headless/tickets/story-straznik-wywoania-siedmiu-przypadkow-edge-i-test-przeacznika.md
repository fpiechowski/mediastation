---
id: 20
type: story
title: "Strażnik wywołania siedmiu przypadków Edge i test przełącznika -EdgeOnly"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [15]
hitl: false
risk: medium
tracker_id: "MED-106"
remote: "nimbalyst://MED-106"
tracker_status: backlog
---

# Strażnik wywołania siedmiu przypadków Edge i test przełącznika -EdgeOnly

## Description

Źródło: retro epic-kontrakt-strony-headless, R1; ustalenia D1 i D15. Nic nie sprawdza, że siedem przypadków Edge naprawdę biegnie: jedyne wywołanie `Invoke-EdgeHeadlessCases` w normalnym biegu to `tools/check-checks-module.ps1:1910`, a reguła `edge-cases-never-skip` czyta tylko ciało funkcji. Gdy ktoś owinie wywołanie w `if (-not $NoDesktop)` albo je usunie, bramka z `-NoDesktop` nie drukuje żadnej linii tych przypadków i zostaje zielona. Przełącznik `-EdgeOnly` (`:438-448`) nie biegnie w żadnym teście ani kroku bramki.
Zakres: nowy przypadek AST w `check-checks-module.ps1`: plik ma dokładnie jedno wywołanie `Invoke-EdgeHeadlessCases` na najwyższym poziomie bloku głównego, poza gałęzią z `$NoDesktop` (plus wywołanie w gałęzi `-EdgeOnly`). Przebieg `-EdgeOnly` (7 linii `CASE PASS`) jest w teście albo w self-teście.
Nie zmienia treści siedmiu przypadków ani reguły wyboru celu (to robi 4.21). Nie zmienia architektury.

## Requirements

Verify: (1) Próby ujemne na źródle w pamięci: wywołanie usunięte i wywołanie w `if (-not $NoDesktop)` dają czerwony przypadek z nazwą reguły. (2) Przebieg `-EdgeOnly` daje 7 linii `CASE PASS` i jest pokryty testem albo self-testem (nazwa w planie). (3) Bieg `-NoDesktop` zielony w Windows PowerShell 5.1 i w PowerShell 7; liczba przypadków nie spada. (4) `dotnet test --filter "Category!=Desktop"` i bramka `GATE PASS`, linia `CHECKS ... deferred=0`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
