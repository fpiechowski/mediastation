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

Druga połowa powrotu (Done when 4 i 5; AD-20, „`-NoDesktop`” i „Raport bramki”). Epic-mapa-pokrycia (ticket 3.21, na master) już podzieliła listy; ten ticket ich nie dzieli. Stan na master: `tools/check-checks-module.ps1` ma `$desktopCases` (8) i `$deferredEdgeCases` (7 nazw), linie `CASE SKIP <przypadek>: deferred DW-409` i `DEFERRED excluded=<n>` oraz strażnika AST gałęzi `-NoDesktop` (`Get-NoDesktopBranchProblems`). `tools/run-gates.ps1` ma `$allowedSkipReasons = @('-NoDesktop', 'deferred DW-409')`, liczenie linii `CASE SKIP` wg DW-428 i pole `deferred=` w linii `CHECKS`; `deferred` większe od 0 nie jest tam FAIL (komentarz: decyduje epika kontraktu strony). Test potykacza z ADR już istnieje w `RunGatesScriptTests` (krok `npm-test-edge` w tabeli, a lista odroczona ma nazwę = porażka; przypadki `l3-and-names`, `l3-and-empty-list`); ticket go zachowuje i nie pisze drugiego.
Zmiany: (a) `$deferredEdgeCases` zostaje jako pusty literał `@()`. Strażnik AST i test potykacza wymagają jednego przypisania listy na najwyższym poziomie; lista usunięta to błąd (`missing-list`). 7 przypadków biegnie pod `-NoDesktop` jak przypadki czyste, a gałęzie `SKIP … deferred DW-409` znikają. (b) Brak `msedge.exe` w bramce to FAIL przypadków Edge z powodem, nie `SKIP`. Linie `SKIP fetch-interceptor-live: …` i sprawdzenie „port zajęty” (dziś `$livePortBusy`) znikają; port 0 jest z ticketu 6. Jak FAIL wskazuje siedem przypadków przy pustej liście, wybiera plan (np. osobna stała lista nazw, którą strażnik AST też widzi). (c) Linia `DEFERRED excluded=0` zostaje w checku: brak linii to nadal FAIL kroku (strażnik, który nic nie znajduje, pada). W `run-gates.ps1` powód `deferred DW-409` znika z `$allowedSkipReasons` (każdy taki `SKIP` to FAIL), `deferred` większe od 0 to FAIL kroku i `GATE FAIL`, raport ma `CHECKS … deferred=0`, a `RUNNER check … skipped=` liczy tylko pulpit (16). (d) Zaślepki self-testu bramki mają dziś `deferred=14` i `DEFERRED excluded=7` (przypadki `all-pass`, `pure-fail`, `no-nodesktop-line`, `no-host`, `case-fail-exit-zero`, `no-deferred-line`, `deferred-count-mismatch`): dostają 0, a `deferred-count-mismatch` zamienia się na `deferred-above-zero` (FAIL). (e) Wpis DW-409 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md` dostaje `status: resolved` z odsyłaczem do ticketu i commitu, razem z linią `Update`; wpis DW-419 (podział list) nie zmienia się.
Zmienia też self-test `check-checks-module.ps1` i opis w nagłówku (linie o `fetch-interceptor-live-*`, `SKIP` i `$deferredEdgeCases`) tak, by zgadzały się z kodem. Czas kroku `check-checks-module` rośnie o czas Edge; plan podaje czas z jednego biegu na ALDER, a decyzję o przyroście podejmuje Epic Lead w Notes epiki (AD-20, „Czas bramki”).
Nie dodaje kroku `npm-test-edge` (ticket 8).

## Requirements

Verify: (1) Pełna bramka na ALDER: `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `RUNNER check … skipped=16`, brak linii `SKIP fetch-interceptor-live` i `deferred DW-409`, `GATE PASS`; siedem przypadków ma linie `CASE PASS` w obu edycjach. (2) Self-test bramki (5.1 i pwsh): zaślepka z `deferred=1` daje `FAIL` i `GATE FAIL`; zaślepka z linią `CASE SKIP <przypadek>: deferred DW-409` daje FAIL kroku; zaślepka bez linii `NODESKTOP` albo `DEFERRED` dalej daje FAIL kroku. (3) Przypadek ujemny `check-checks-module`: ścieżka `msedge.exe` podmieniona w teście na nieistniejącą daje FAIL przypadków (a nie `SKIP`), bez zmiany pliku repo. (4) `RunGatesScriptTests`: test potykacza dalej zielony (`l3-and-names` daje problem, `l3-and-empty-list` nie); pusta lista `@()` przechodzi strażnika AST (`Get-NoDesktopBranchProblems`) bez problemu. (5) `grep -n "deferred DW-409" tools` trafia tylko w komentarze historyczne i przypadki ujemne self-testu; `$deferredEdgeCases = @()` jest w skrypcie. (6) `dotnet test --filter "Category!=Desktop"` zielone; wpis DW-409 zamknięty.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-kontrakt-strony-headless/epic-kontrakt-strony-headless.md
