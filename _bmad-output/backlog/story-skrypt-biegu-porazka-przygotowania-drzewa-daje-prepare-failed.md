---
id: 39
type: story
title: "Skrypt biegu: porażka przygotowania drzewa daje `prepare-failed`, a dowód pozycji nazywa limit wywołania"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-152"
remote: "nimbalyst://MED-152"
tracker_status: done
---

# Skrypt biegu: porażka przygotowania drzewa daje `prepare-failed`, a dowód pozycji nazywa limit wywołania

## Description

Źródło: DW-521 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Błąd przygotowania żywego biegu daje zawsze `no-build`…”) i decyzja Winstona w AD-22, „Wyniki i powody skryptu biegu” (2026-12-22 (auto), retro epic-zywy-bieg-raz-na-epike W2 (c)).

Dziś każda porażka kroku 4 AD-21 (worktree biegu, `git clean`, `npm ci`, `npm run contracts`, `npm run build:page`, `dotnet publish`, publish bez `MediaStation.exe`, inny HEAD drzewa) daje każdej pozycji `could-not-run no-build`. AD-22 mówi, że Lead nie ponawia `no-build`, więc chwilowy stan maszyny (proces trzyma plik w drzewie, brak sieci przy `npm ci`) daje ticket naprawczy na każdą pozycję. AD-22 rozdziela to na dwa powody:

- porażka przygotowania drzewa biegu, także po limicie 30 min kroku, daje każdej pozycji nowy powód skryptu `prepare-failed` (`could-not-run`; Lead ponawia jak `busy`, najwyżej 3 próby na SHA);
- `no-build` zostaje tylko powodem linii `STEP` checku, któremu brak wyjścia builda (jedno znaczenie na powód).

Druga część: wywołanie checku zatrzymane limitem 30 min zostaje `could-not-run no-step-line` dla kroków bez linii (Lead tego nie ponawia), ale `evidence` pozycji ma nazwać limit. Dziś limit widać tylko w zdarzeniu `invocation` w `run.jsonl`.

Priorytet wysoki: ta zmiana kodu musi być na `master` przed `live_run = true` (AD-21, „Przełączenie `live_run`”, stan 2026-12-22). Do tej zmiany Lead czyta `could-not-run no-build` z dowodem `the tree of the run was not built` jak `prepare-failed` (`fp-lead-core`, `references/live-run.md`).

Ticket nie uruchamia żywego biegu. Cały dowód to self-test skryptu na fałszywych szwach i bramka na bieżącej maszynie.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `dotnet build MediaStation.slnx`, potem `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` w PowerShell 7 i w Windows PowerShell 5.1, oba `SELFTEST PASS`; nowe przypadki są czerwone na starej logice (czerwona asercja z nazwą przypadku, nie błąd składni); mutacja reguły `prepare-failed` daje czerwień; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Porażka przygotowania daje `prepare-failed`**
   **Given** bieg skryptu na fałszywych szwach, w którym krok przygotowania drzewa biegu pada
   **When** pada co najmniej jeden z przypadków: krok budowy z kodem różnym od 0, krok budowy po limicie czasu kroku, publish bez `MediaStation.exe`, folder drzewa, który nie jest worktree repozytorium
   **Then** każda pozycja biegu ma `could-not-run prepare-failed`; zdarzenie `stop` ma `phase: build` i `reason: prepare-failed`; zdarzenie `build` ma `ok: false` i błąd kroku; `evidence` pozycji dalej zaczyna się od `the tree of the run was not built`

2. **REQ-02: `no-build` zostaje powodem linii `STEP`**
   **Given** bieg skryptu z dobrym przygotowaniem i checkiem, który drukuje `STEP <n> COULD-NOT-RUN no-build`
   **When** skrypt ocenia pozycję tego kroku
   **Then** pozycja ma `could-not-run no-build`, jak przed ticketem; żaden przypadek przygotowania nie daje już `no-build`

3. **REQ-03: Dowód pozycji nazywa limit wywołania**
   **Given** wywołanie checku zatrzymane limitem czasu wywołania (fałszywy check, krótki limit)
   **When** skrypt ocenia kroki bez linii `STEP`
   **Then** każdy taki krok ma `could-not-run no-step-line`, jak przed ticketem, a jego `evidence` nazywa limit wywołania i jego wartość w minutach; wywołanie, które skończyło się przed limitem, nie ma tego tekstu w `evidence`

4. **REQ-04: Raport i kod wyjścia**
   **Given** bieg z porażką przygotowania
   **When** skrypt kończy bieg
   **Then** `report.json` ma `verdict` `could-not-run`, ostatnia linia to `LIVE-RUN could-not-run <ścieżka report.json>`, kod wyjścia 2; `prepare-failed` nie jest powodem linii `STEP` modułu checków (lista powodów kroku w `tools/MediaStation.Checks.psm1` się nie zmienia)

5. **REQ-05: Opisy w skrypcie są aktualne**
   **Given** opisy reguł budowy drzewa w `tools/live-run.ps1` (pomoc skryptu, część „The real run”) i w komentarzach `tools/live-run/start.ps1` i `tools/live-run/report.ps1`
   **When** plan przechodzi grep `no-build` w `tools/live-run.ps1` i `tools/live-run/`
   **Then** każde trafienie o porażce przygotowania mówi `prepare-failed`; trafienia o linii `STEP` checku i o `dotnet test --no-build` zostają; plan podaje listę trafień i decyzję dla każdego

6. **REQ-06: Mutacja reguły jest czerwona**
   **Given** przełącznik testowy `-BreakRule` skryptu (wzór `build-stop`, `call-limit`)
   **When** reguła `prepare-failed` jest celowo zepsuta (porażka przygotowania daje znów `no-build`) i reguła dowodu limitu jest celowo zepsuta (dowód bez nazwy limitu)
   **Then** self-test daje `CASE FAIL` dla każdej z tych dwóch mutacji; liczba przypadków self-testu nie spada

7. **REQ-07: Wpis DW jest aktualny**
   **Given** `_bmad-output/initiative-mediastation-mvp/deferred-work.md`
   **When** ticket się kończy
   **Then** DW-521 ma status `done` z datą i odnośnikiem do tego ticketu; plan wymienia teksty poza ticketem, które mówią „do zmiany DW-521” (AD-22, `references/live-run.md:29`), pod `Open` dla Leada

## Boundaries

- Poza ticketem: tekst AD-22 i AD-21 w architekturze (Winston), `fp-lead-core` i jego `references/live-run.md` (Process Lead), `AGENTS.md`, `_bmad/custom/*`. Ticket tylko zgłasza pod `Open`, które zdania mówią „do zmiany DW-521”.
- Poza ticketem: przełącznik `live_run` (decyzja użytkownika) i każdy żywy bieg. Ticket nie uruchamia `tools/live-run.ps1` bez `-SelfTest`.
- Poza ticketem: limit wywołania i limit kroku budowy (oba 30 min) zostają; ticket nie zmienia ich wartości.
- Must not change: powody linii `STEP` modułu checków, ranga wyników (`fail`, `could-not-run`, `excluded`, `not-applicable`), reguła `excluded` (DW-522), kolejność kroków AD-21.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-521 (źródło), DW-522 (reguła `excluded`, bez zmiany kodu)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-22 „Wyniki i powody skryptu biegu” (punkty „Porażka przygotowania drzewa biegu” i „Limit wywołania”), AD-21 krok 4 i „`could-not-run` i ponowienie”
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, `## Findings` D2
- skill — .agents/skills/fp-lead-core/references/live-run.md, „What each result asks” (już zna `prepare-failed`)
- tool — tools/live-run.ps1 (`-SelfTest`, `-BreakRule`), tools/live-run/report.ps1 (`Invoke-LiveRunPipeline`, zatrzymanie po buildzie), tools/live-run/start.ps1 (`Invoke-LiveRunPrepare`, `Invoke-LiveRunProcess`)

## Notes

- Decision: DW-521 to ticket backlogu, nie ticket epiki: epic-zywy-bieg-raz-na-epike jest zbudowana i czeka na odbiór użytkownika; zmiana kodu musi być przed `live_run = true` (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: priorytet wysoki (P1): to jedyna zmiana kodu, którą AD-21 stawia przed `live_run = true` (2026-12-22 (auto)).
- Decision: ryzyko `medium`: zły powód po porażce przygotowania daje albo ticket naprawczy na każdą pozycję (`no-build`), albo ponowienie trwałego błędu skryptu do 3 razy; produkt się nie zmienia (2026-12-22 (auto)).
- Decision: typ `story` (typ `task` trackera): nowy powód z decyzji architektury, a nie błąd zachowania wobec starej reguły (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- Decision: kryteria REQ-01 i REQ-06 wymieniają przypadki z nazwy, bez stałej liczby przypadków self-testu (2026-12-22 (auto)).
- Decision: kryteria w formie Given/When/Then, jak backlog-36 do backlog-38; ostrzeżenia `spec_lint.py` (EARS `shall`, długość zdania) są doradcze i zostają (2026-12-22 (auto)).
- 2026-12-22 (auto): zmergowany razem z backlog-39, 40, 42 i 44 pod jedną bramką integracyjną (`GATE PASS` na ALDER); merge na master `33361e58`.
