---
id: 7
type: story
title: "Siedem przypadków Edge wraca do bramki: lista odroczona znika, SKIP = FAIL (zamyka DW-409)"
parent: epic-kontrakt-strony-headless
covers: [R9]
after: [6]
hitl: false
risk: medium
tracker_id: "MED-79"
remote: "nimbalyst://MED-79"
tracker_status: backlog
---

# Siedem przypadków Edge wraca do bramki: lista odroczona znika, SKIP = FAIL (zamyka DW-409)

## Description

Druga połowa powrotu (Done when 4 i 5; AD-20, „`-NoDesktop`” i „Raport bramki”). Pierwszy krok: sprawdza, że lista odroczona istnieje (`$deferredEdgeCases`, linie `SKIP <przypadek>: deferred DW-409`, `DEFERRED excluded=<n>`, pole `deferred=` w linii `CHECKS` z epic-mapa-pokrycia, ticket 3.21); gdyby jej nie było, dzieli listę 15 nazw sam według ADR. Potem: (a) lista odroczona i jej gałąź znikają z `check-checks-module.ps1`; 7 przypadków biegnie pod `-NoDesktop` jak przypadki czyste; (b) każdy `SKIP` przypadku Edge w bramce (brak `msedge.exe`) to FAIL kroku z powodem; linie `SKIP fetch-interceptor-live: …` znikają, a w skrypcie nie zostaje żadne sprawdzenie „port zajęty” dla tych przypadków; (c) linia `DEFERRED excluded=` znika z checku; w `tools/run-gates.ps1` pole `deferred=` w linii `CHECKS` zostaje i `deferred` większe od 0 to FAIL; `CHECKS … deferred=0` w raporcie; `desktopExcluded` liczy tylko pulpit (16 z dwóch edycji); (d) test tekstu bramki (`RunGatesScriptTests`) pada, gdy krok L3 (`npm-test-edge`) jest w tabeli, a lista odroczona ma nazwę (przypadek na tekście w pamięci); (e) wpis DW-409 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` dostaje `status: resolved` z odsyłaczem do ticketu i commitu, razem z linią `Update`; wpis DW-419 (podział list) nie zmienia się.
Zmienia też self-test `check-checks-module.ps1` i opis w nagłówku (linie o `fetch-interceptor-live-*` i `SKIP`) tak, by zgadzały się z kodem. Czas kroku `check-checks-module` rośnie o czas Edge; plan podaje czas z jednego biegu na ALDER, a decyzję o przyroście podejmuje Epic Lead w Notes epiki (AD-20, „Czas bramki”).
Nie dodaje kroku `npm-test-edge` (ticket 8).

## Requirements

Verify: (1) Pełna bramka na ALDER: `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, brak linii `SKIP fetch-interceptor-live`, `GATE PASS`; siedem przypadków ma linie `CASE PASS` w obu edycjach. (2) Self-test bramki (5.1 i pwsh): zaślepka z `deferred=1` daje `FAIL` i `GATE FAIL`; zaślepka bez linii `NODESKTOP` dalej daje FAIL kroku. (3) Przypadek ujemny `check-checks-module`: ścieżka `msedge.exe` podmieniona w teście na nieistniejącą daje FAIL przypadku (a nie `SKIP`), bez zmiany pliku repo. (4) `RunGatesScriptTests`: przypadek ujemny „krok L3 w tabeli i lista odroczona z nazwą” pada; przypadek „lista usunięta” przechodzi. (5) `grep -n "deferredEdgeCases\|deferred DW-409" tools` bez trafień w kodzie (komentarze historyczne dopuszczone). (6) `dotnet test --filter "Category!=Desktop"` zielone; wpis DW-409 zamknięty.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
