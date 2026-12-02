---
id: 4
type: story
title: "tools/run-gates.ps1: L0–L2, raport i kod wyjścia (tracer)"
parent: epic-bramka-i-ci
covers: [R8, R10]
after: [2, 3, 11, 12]
hitl: false
risk: medium
tracker_id: "MED-29"
remote: "nimbalyst://MED-29"
tracker_status: backlog
---

# tools/run-gates.ps1: L0–L2, raport i kod wyjścia (tracer)

## Description

Tracer bullet epiki: cienki, ale kompletny skrypt bramki z AD-20. `tools/run-gates.ps1` (Windows PowerShell 5.1 i pwsh 7) uruchamia: (a) `dotnet test` całego rozwiązania z `--filter "Category!=Desktop"`, raz, z TRX do `-LogDir`; (b) w `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` (`npm run contracts` to osobny krok od testów). Raport: `PASS|FAIL <krok> <s> s` dla każdego kroku; `DOTNET passed=<n> failed=<n> skipped=<n> desktopExcluded=<n>`, gdzie `skipped` liczy się z TRX, a `desktopExcluded` z listy testów platformy testów (testy z cechą `Desktop`), nie z tekstu; `GATE PASS|FAIL`. Kod 0 tylko gdy każdy krok to PASS i `skipped=0` (zamyka DW-347 po stronie bramki). Parametry: `-LogDir` (domyślnie `%TEMP%\mediastation-briefs\<ref>-gate\`, pełny wynik każdego kroku), `-Ref`. Mutex sesji `Local\MediaStation.Gate`: skrypt bierze go i czeka (`max_concurrency` 2). Skrypt zawsze biegnie cały zestaw, bez wyboru po zmienionych ścieżkach, i nie startuje aplikacji, Edge z oknem ani konta.
W skrypcie zostają dwa nazwane miejsca (komentarz i pusta funkcja, która nic nie drukuje): `Invoke-EdgeStep` (`npm run test:edge`, dochodzi z epic-kontrakt-strony-headless) i `Invoke-MapStep` (test mapy, ostatni krok, epic-mapa-pokrycia). Każde ma jedno miejsce wołania, tuż przed raportem.
Test w `MediaStation.Core.Tests` (wzór `ReleaseWorkflowTests`) czyta `tools/run-gates.ps1` i sprawdza filtr `Category!=Desktop`, kolejność kroków i trzy linie raportu. `-SelfTest` skryptu (stub kroków, bez dotnet i npm) dowodzi, że `skipped=1` albo krok FAIL daje `GATE FAIL` i kod różny od 0.
Decision (2026-12-02 (auto), Sofia): ticket zaczyna od L0–L2 i raportu, bo to najcieńsza ścieżka przez skrypt, raport i kod wyjścia; self-testy i czyste testy dochodzą w ticketach 5 i 6. `-SelfTest` bramki nie woła `run-all-check-selftests.ps1` (rekurencja).

## Requirements

Verify: (1) `pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest` i to samo w `powershell -NoProfile -ExecutionPolicy Bypass -File`: exit 0 i `GATE PASS`; ze stubem `skipped=1` albo krokiem FAIL: `GATE FAIL` i exit różny od 0. (2) Pełny bieg `tools/run-gates.ps1` na tej maszynie: `PASS <krok>` dla każdego kroku, `DOTNET passed=<n> failed=0 skipped=0 desktopExcluded=<n>` z `desktopExcluded` równym liczbie testów klas z cechą `Desktop` (policzonej osobno w planie), `GATE PASS`, exit 0; pełny wynik w `-LogDir`. (3) Test w Core.Tests czyta skrypt i jest zielony. (4) Drugi bieg czeka na mutex (self-test z zajętym mutexem), nie startuje równolegle. (5) Żaden krok nie startuje aplikacji ani Edge z oknem (czytanie skryptu). Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
