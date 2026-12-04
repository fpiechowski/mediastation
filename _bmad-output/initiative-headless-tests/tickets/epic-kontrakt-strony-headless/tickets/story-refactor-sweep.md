---
id: 15
type: story
title: "Refactor sweep"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14]
hitl: false
risk: low
tracker_id: "MED-87"
remote: "nimbalyst://MED-87"
tracker_status: backlog
---

# Refactor sweep

## Description

Zamyka epikę. Czeka na wszystkie wpisy 1–14. Zakres ustala na starcie z planów i przeglądów, które epika odroczyła: tylko sprzątanie (zduplikowane pomocniki harnessu, wspólne stałe `layout.css`, nazwy, komentarze i nagłówki zgodne z kodem). Zakres wypchnięty z innego ticketu jest nowym ticketem, nie częścią sweepu. Sprawdza też, że komentarze w `tools/check-checks-module.ps1`, `tools/run-gates.ps1` i `.github/workflows/ci.yml` nie mówią o liście odroczonej ani o „no Edge step yet”.
Decision (2026-12-03 (auto), Sofia): sweep jest domyślny dla epiki z więcej niż trzema wpisami i nie ma zamykającego testu E2E: `npm run test:edge` w bramce (ticket 8) i test mutacji (ticket 5) są zintegrowaną weryfikacją epiki.

## Requirements

Verify: (1) Zakres sweepu spisany w planie z odsyłaczami do planów i przeglądów, z których pochodzi; brak zmian zachowania. (2) `grep -rn "deferredEdgeCases\|deferred DW-409\|no Edge step yet" tools .github` bez trafień w kodzie i komentarzach. (3) `npm run test:edge`, `npm test`, `node --test tools/*.test.mjs`, `dotnet test --filter "Category!=Desktop"` i bramka zielone; liczby `passed` przed i po sweepie w planie są równe.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
