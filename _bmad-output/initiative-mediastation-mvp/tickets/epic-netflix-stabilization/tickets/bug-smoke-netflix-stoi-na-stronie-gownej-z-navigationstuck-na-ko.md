---
id: 1
type: bug
title: "`--smoke netflix` stoi na stronie głównej z `navigationStuck` na końcowym kodzie epiki 7"
parent: epic-netflix-stabilization
covers: [R1]
after: [epic-netflix-dpad]
refined: true
hitl: false
risk: high
severity: P2
---

# `--smoke netflix` stoi na stronie głównej z `navigationStuck` na końcowym kodzie epiki 7

## Description

`--smoke netflix` to bramka regresji Netflixa (R11 epiki 7, AD-13), a na kodzie, który użytkownik odebrał, w 3 z 4 przebiegów na żywo nie dochodzi z `/browse` do odtwarzania: trzy OK na stronie głównej nie zmieniają ekranu i przebieg kończy się `navigationStuck`. Smoke ma znowu przechodzić start, `hello`, profil albo `profileGate: skipped`, odtwarzanie ≥ 1080p, pauzę i Back, a porażka ma mówić, na którym ekranie i kroku stanęła. Ryzyko `high`: bez zielonego smoke każda dalsza zmiana strony (ta epika, `epic-osk`) nie ma bramki.

## Reproduction

1. UM760, build z `8a33bf6`, Netflix zalogowany, brak innych sesji na żywej maszynie, nakładka wyłączona.
2. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` (dwa przebiegi na żywo w jednym wywołaniu); powtórzyć wywołanie.
3. Actual (odbiór epiki 7, S1, 2026-11-08): przebieg 1 zielony (bramka profilu pokazana), przebieg 2 i oba przebiegi powtórzenia czerwone: `smokeReport {"passed":false,"exitCode":8,"steps":["window","hello","stop"],"failure":"navigationStuck","keySystem":null,"maxHeight":null,"lastScreen":"browse"}`, `profileGate skipped`, brak `pageScreen watch`, `VERDICT FAIL (28 problems)`. Logi: `%TEMP%/acc2/s1-keep.log`, `%TEMP%/acc2/s1b.log` na UM760.
4. Expected: `exitCode 0`, kroki do `back`, `maxHeight ≥ 1080`, key system w raporcie.

## Cause Hypothesis

`navigationStuck` znaczy, że smoke wysłał najwięcej OK na jedną wizytę ekranu (`MaxOksPerScreen`, 3), a ekran został `browse`. OK trafia więc w coś, co na `/browse` nie otwiera karty ani odtwarzania: fokus PageRuntime po starcie bez bramki profilu stoi na elemencie, który nie jest kartą (np. billboard albo element dodany przez Netflixa), albo OK na karcie przestał otwierać modal po zmianie DOM Netflixa. Za pierwszym przebiegiem z bramką profilu smoke przeszedł, więc różnica może leżeć w pierwszym `browse` bez bramki. Kontrola pauzy (S2, `browseTitleRan false`) też stanęła na `/browse` (Assumption w Notes epiki).

## Acceptance Criteria

1. **Smoke przechodzi od strony głównej do odtwarzania**
   **Given** zalogowany Netflix na bieżącej maszynie, z bramką profilu albo bez niej
   **When** `tools/check-smoke.ps1 -Publish` biegnie dwa razy po kolei
   **Then** każde wywołanie kończy się kodem 0, a każdy `smokeReport` ma kroki do `back`, `maxHeight ≥ 1080`, key system i `profileGate`
2. **Porażka nawigacji mówi, gdzie stanęła**
   **Given** strona, na której OK nie zmienia ekranu
   **When** smoke kończy się `navigationStuck` albo `navigationTimeout`
   **Then** raport albo log tego przebiegu nazywa ostatni ekran i to, w co trafiły OK (rodzaj celu fokusu), bez treści strony, tytułów i danych konta
3. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction (Vitest na oczyszczonym fixture'ze, gdy przyczyna leży w driverze, albo test `SmokeFlow`, gdy w automacie), and one covers each related case the fix touched
4. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** smoke passes in two consecutive calls and the evidence shows the earlier red came from the environment (np. stan konta albo sieci), recorded in Notes — this supersedes 1 and 3

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R1
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S1 i S1 (rerun 1)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-13 (Smoke)
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-smoke-netflix-przechodzi-profil-odtwarzanie-pauze-i-back-plan.md

## Notes

- Decision (2026-11-09 (auto), Sofia): ryzyko `high`, bo smoke jest bramką regresji dla reszty tej epiki i dla `epic-osk`; check beyond the criteria: po naprawie jeden przebieg `tools/check-netflix-dpad.ps1` (kod 0 albo 2 z `noGate`/`promptGaps`/`loginGap`), bo driver i fokus na `/browse` są wspólne.
- Assumption: Netflix nie pokaże `limit` w czasie przebiegów; `limit` daje nie dotyczy z powodem (Constraints epiki 7).
