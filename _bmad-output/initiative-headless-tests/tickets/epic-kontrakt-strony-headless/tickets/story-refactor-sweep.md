---
id: 15
type: story
title: "Refactor sweep"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 18]
hitl: false
risk: low
tracker_id: "MED-87"
remote: "nimbalyst://MED-87"
tracker_status: backlog
---

# Refactor sweep

## Description

Zamyka epikę. Czeka na wszystkie wpisy 1–14 i 16–18. Zakres ustala na starcie z planów i przeglądów, które epika odroczyła: tylko sprzątanie (zduplikowane pomocniki harnessu, wspólne stałe `layout.css`, nazwy, komentarze i nagłówki zgodne z kodem). Do zakresu należy też DW-454 (a) i (c) z epic-mapa-pokrycia (część (b), komentarz `Invoke-EdgeStep`, robi ticket 8): (a) w `tools/run-gates.ps1` `Get-NoDesktopCount` robi to samo co `Get-CountLine -Name NODESKTOP`, a grupowanie PASS/FAIL/SKIP w `Get-TrxCounts` powtarza `Get-RunnerRecords`; (c) nazwy przypadków `map-list (<n> entries: ...)` i `split-files (<n> files: ...)` w `tools/check-dpad-verdict.ps1` (ok. linie 231 i 237) mają liczbę i listę w nazwie, a nazwa przypadku jest id w inwentarzu i w mapie, więc zmiana nazwy zmienia id: ticket poprawia też odwołania w `tools/coverage-map.json` i w `RunGatesScriptTests`. Plan sprawdza numery linii, bo ticket 8 zmienia ten plik. Zakres wypchnięty z innego ticketu jest nowym ticketem, nie częścią sweepu. Sprawdza też, że komentarze w `tools/check-checks-module.ps1`, `tools/run-gates.ps1` i `.github/workflows/ci.yml` nie mówią o liście odroczonej ani o „no Edge step yet”.
Decision (2026-12-03 (auto), Sofia): sweep jest domyślny dla epiki z więcej niż trzema wpisami i nie ma zamykającego testu E2E: `npm run test:edge` w bramce (ticket 8) i test mutacji (ticket 5) są zintegrowaną weryfikacją epiki.

## Requirements

Verify: (1) Zakres sweepu spisany w planie z odsyłaczami do planów i przeglądów, z których pochodzi; brak zmian zachowania. (2) `grep -rn -e "no Edge step yet" -e "Invoke-EdgeStep" tools .github tests` bez trafień; `$deferredEdgeCases` jest pustym literałem (strażnik AST), a komentarze nie opisują listy odroczonej jako niepustej. (2a) DW-454 (a) i (c): w `tools/run-gates.ps1` jeden pomocnik liczący linię `<Name> excluded=<n>` i jedno grupowanie wyników TRX i inwentarza; nazwy przypadków `check-dpad-verdict` bez liczb, a test mapy i bramka zielone z nowymi nazwami. (3) `npm run test:edge`, `npm test`, `node --test tools/*.test.mjs`, `dotnet test --filter "Category!=Desktop"` i bramka zielone; liczby `passed` przed i po sweepie w planie są równe.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
