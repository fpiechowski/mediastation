---
id: 45
type: story
title: "Krótszy self-test skryptu biegu: co najmniej 200 s mniej czasu bramki"
parent: backlog
covers: []
after: ["MED-152", "MED-156"]
assignee: ""
refined: true
hitl: false
risk: medium
tracker_id: "MED-159"
remote: "nimbalyst://MED-159"
tracker_status: done
---

# Krótszy self-test skryptu biegu: co najmniej 200 s mniej czasu bramki

## Description

Źródło: DW-525 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, wpis „Krótszy self-test skryptu biegu: ok. 300 s mniej czasu bramki”) i retro epic-zywy-bieg-raz-na-epike (P9, R2). Ticket zamyka DW-525.

Bramka `-Ref 6.21` (ALDER, 2026-12-22) trwała 1838,9 s (suma kroków), ok. 640 s ponad bazę ok. 1200 s z AD-20. Kroki `live-run [5.1]` i `live-run [7]` dają razem 554,6 s. Bieg w pwsh 7 (282,6 s, 227 przypadków): `Invoke-BreakRuleCases` 151 s (25 procesów potomnych; `break-rule-call-limit` i `break-rule-input-stop` po 32 s), `Invoke-GateMutexCases` 45,5 s, `Invoke-ProcessCases` 42 s, `Invoke-StartCases` 28 s. Każdy ticket płaci ten czas w każdej bramce.

Szwy, które skracają bieg bez utraty dowodu (retro R2):

- krótszy sen fałszywego checku (2-3 s) i krótszy limit (ok. 0,02 min);
- mutacje reguł w procesie (`$script:LiveRunBrokenRule`) w miejsce procesu potomnego na regułę, poza mutacjami, które wymagają procesu;
- krótsze trzymania mutexu (1-2 s) i trzymacz w wątku, poza `pipeline-gate-mutex-held` (Done when 6 epiki wymaga tam drugiego procesu);
- przypadki BreakRule w jednej edycji PowerShell.

Priorytet średni (P2). Kolejność: po backlog-39 i backlog-43 (ten sam skrypt biegu i jego self-test). Nie biegnie obok ticketu 7.7 (epic-nocna-sonda-dryfu, zmienia `tools/live-run.ps1`). Winston W1 (AD-20, budżet czasu bramki) czeka na wynik tego ticketu.

## Requirements

Verify: na bieżącej maszynie (zapisz jej nazwę w planie) `pwsh -NoProfile -File tools/live-run.ps1 -SelfTest` w PowerShell 7 i w Windows PowerShell 5.1, oba `SELFTEST PASS`; `pwsh -NoProfile -File tools/run-gates.ps1 -Ref <ref>` raz, w tle, z limitem co najmniej 45 min, `GATE PASS`. Żywe punkty: `not-applicable`, powód `live checks off`.

1. **REQ-01: Czas self-testu spada**
   **Given** raport bramki ticketu
   **When** plan porównuje czasy kroków `live-run [5.1]` i `live-run [7]` z wartością 554,6 s
   **Then** suma obu kroków jest co najmniej 200 s mniejsza niż 554,6 s; plan podaje czas każdego kroku przed i po (przed: z bramki na bazie ticketu na tej samej maszynie, gdy jest inna niż ALDER)

2. **REQ-02: Liczba przypadków nie spada**
   **Given** self-test przed i po zmianie
   **When** plan liczy linie `CASE` w każdej edycji
   **Then** liczba przypadków po zmianie jest równa albo większa; plan podaje obie liczby i listę przypadków usuniętych albo połączonych (gdy są), z nazwą przypadku, który przejął dowód

3. **REQ-03: Każda mutacja reguły jest dalej czerwona**
   **Given** każda mutacja `-BreakRule` (przypadki `break-rule-*`)
   **When** self-test ją uruchamia, w procesie albo w procesie potomnym
   **Then** każda daje `CASE FAIL` dla przypadku, który ją łapie, jak przed ticketem

4. **REQ-04: Dowód z drugiego procesu zostaje tam, gdzie go wymaga epika**
   **Given** przypadek `pipeline-gate-mutex-held`
   **When** self-test go uruchamia
   **Then** mutex trzyma drugi proces, jak przed ticketem

5. **REQ-05: Nowa baza czasu bramki**
   **Given** bramka ticketu
   **When** ticket się kończy
   **Then** plan podaje nową sumę kroków i czas wall bramki na bieżącej maszynie; pod `Open` jest zdanie dla Winstona (AD-20 „Czas bramki”, W1) i dla Process Leada (czas bramki w AGENTS.md)

6. **REQ-06: DW-525 jest zamknięty**
   **Given** wpis DW-525
   **When** ticket się kończy
   **Then** DW-525 ma `status: done` z datą, odnośnikiem do backlog-45 i nowym czasem kroków `live-run`

## Boundaries

- Poza ticketem: reguły skryptu biegu i ich wyniki (ticket zmienia tylko self-test i jego szwy), `tools/run-gates.ps1` (limity kroków bez zmiany), tekst AD-20, AGENTS.md, `fp-lead-core`.
- Poza ticketem: przełącznik `live_run` i każdy żywy bieg.
- Must not change: dowód Done when 6 epiki (drugi proces w `pipeline-gate-mutex-held`), lista przypadków `break-rule-*`, które dają czerwień.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-525 (źródło)
- retro — _bmad-output/initiative-headless-tests/tickets/epic-zywy-bieg-raz-na-epike/epic-zywy-bieg-raz-na-epike-retrospective.md, `## Findings` P9, `### (a) Remediacja` R2, W1
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-20 „Czas bramki”
- tool — tools/live-run.ps1 (`-SelfTest`, `-BreakRule`, `Invoke-BreakRuleCases`, `Invoke-GateMutexCases`, `Invoke-ProcessCases`, `Invoke-StartCases`), tools/run-gates.ps1 (kroki `live-run [5.1]` i `[7]`)

## Notes

- Decision: DW-525 dostaje ticket backlogu. Retro (R2) i remediacja retro (2026-12-22) mówiły „wpis DW, nie ticket” dla epiki epic-zywy-bieg-raz-na-epike; wpis ma dziś właściciela `backlog` i pełny verify, a decyzja użytkownika z 2026-12-22 (limit tygodniowy, Backlog Lead buduje gotowe tickety backlogu) daje mu miejsce w backlogu (2026-12-22 (auto), Sofia, brief Initiative Leada initiative-headless-tests).
- Decision: `after` 39 i 43: ten sam skrypt i jego self-test, a ticket 43 dodaje przypadki, których liczbę REQ-02 liczy; ticket nie biegnie obok ticketu 7.7 (2026-12-22 (auto)).
- Decision: priorytet średni (P2), ryzyko `medium`: zły szew zostawia regułę bez czerwonej mutacji, czyli słabszy dowód skryptu biegu (2026-12-22 (auto)).
- Decision: kryterium czasu jako minimum (200 s), nie stała wartość; liczba przypadków jako minimum (2026-12-22 (auto)).
- Decision: `hitl: false`; żywe punkty `not-applicable`, powód `live checks off` (2026-12-22 (auto)).
- Decision: bramka backlog-45 (2026-12-23 (auto), ALDER): GATE PASS, `live-run [5.1]` 168,6 s + `[7]` 161,0 s = 329,6 s (próg 354,6 s; baza 625,0 s), suma kroków 1891,7 s, wall 2371,6 s; merge `08c85ca6` (`--no-ff`). Bramkę puściłem przed handoffem ticketu 47, mutex był wolny.
