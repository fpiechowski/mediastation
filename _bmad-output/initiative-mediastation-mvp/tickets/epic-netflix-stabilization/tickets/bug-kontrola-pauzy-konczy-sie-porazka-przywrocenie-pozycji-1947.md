---
id: 2
type: bug
title: "Kontrola pauzy kończy się porażką: przywrócenie pozycji -1947,91 s i `browseTitleRan false`"
parent: epic-netflix-stabilization
covers: [R1]
after: [1]
refined: true
hitl: false
risk: medium
severity: P2
---

# Kontrola pauzy kończy się porażką: przywrócenie pozycji -1947,91 s i `browseTitleRan false`

## Description

`tools/check-netflix-pause.ps1` to bramka R7–R9 epiki 7 (pauza przy każdym wyjściu, `page-error`, zamknięcie), a na odebranym kodzie kończy się kodem 1, choć kroki pauzy, Home i zamknięcia na zawieszonej stronie przeszły. Kontrola ma znowu dawać kod 0, a jej odczyt pozycji konta po przewinięciu ma mówić prawdę, bo od niego zależy, czy kontrola zostawia konto tam, gdzie je zastała.

## Reproduction

1. UM760, build z `8a33bf6`, Netflix zalogowany, na koncie odcinek z postępem.
2. `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`.
3. Actual (odbiór epiki 7, S2, 2026-11-08): `PROBLEM: restore: -1947.91 s from the start after the seek, so the position on the account needs checking`, `browse title: ran False, gaps []`, `VERDICT FAIL (1 problems)`, kod 1. Dowody: `%LOCALAPPDATA%/MediaStation/logs/netflix-pause-evidence-20261108-110358`; log `%TEMP%/acc2/s2.log` na UM760.
4. Expected: kod 0, `browseTitleRan: true`, przywrócenie pozycji w granicach kontroli.

## Cause Hypothesis

Ujemna pozycja „od startu” znaczy, że odczyt po przewinięciu porównuje dwie liczby z różnych odcinków albo dokumentów (np. pozycję innego `<video>` po zmianie odcinka) albo że odtwarzacz naprawdę cofnął się o ok. 32 min. `browseTitleRan false` znaczy, że krok tytułu na `/browse` nie ruszył; to ten sam ekran, na którym stanął smoke (1), więc wspólna przyczyna na `/browse` jest prawdopodobna (Assumption w Notes epiki). Rozbieżność pozycji w S27 (5) może mieć to samo źródło.

## Acceptance Criteria

1. **Kontrola pauzy przechodzi**
   **Given** zalogowany Netflix na bieżącej maszynie
   **When** `tools/check-netflix-pause.ps1` biegnie dwa razy po kolei
   **Then** oba przebiegi dają kod 0, z `browseTitleRan: true` i bez problemu `restore`
2. **Konto zostaje tam, gdzie było**
   **Given** odcinek z zapisaną pozycją przed przebiegiem
   **When** kontrola kończy przebieg z przewinięciem
   **Then** pozycja odcinka na koncie po przebiegu różni się od pozycji sprzed przebiegu najwyżej o tolerancję kontroli, a przy większej różnicy kontrola zgłasza problem z obiema pozycjami i odcinkiem, którego dotyczą
3. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction (samotest kontroli albo Vitest produktu, wg miejsca przyczyny), and one covers each related case the fix touched
4. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code after 1
   **Then** the check passes twice and the evidence shows the red came from the cause fixed in 1 or from the account state, recorded in Notes — this supersedes 1–3

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R1
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S2
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-kazde-opuszczenie-netflixa-zatrzymuje-odtwarzanie-a-ok-je-wz-plan.md

## Notes

- Decision (2026-11-09 (auto), Sofia): czeka na 1, bo obie kontrole stanęły na `/browse`; zmiana w `tools/` przechodzi kontrole scalenia z `_bmad/custom/fp-orchestrator.toml`.
