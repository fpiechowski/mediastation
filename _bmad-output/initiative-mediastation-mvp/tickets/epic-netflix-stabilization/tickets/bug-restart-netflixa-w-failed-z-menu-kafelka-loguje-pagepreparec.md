---
id: 7
type: bug
title: "Restart Netflixa w `Failed` z menu kafelka loguje `pagePrepareCloseDropped` i `closeResolved dropped` jako ostrzeżenia"
parent: epic-netflix-stabilization
covers: [R4]
after: [3]
refined: true
hitl: false
risk: low
severity: P3
---

# Restart Netflixa w `Failed` z menu kafelka loguje `pagePrepareCloseDropped` i `closeResolved dropped` jako ostrzeżenia

## Description

Restart Netflixa z menu kafelka po nieudanej adopcji zostawił w logu dwa ostrzeżenia, choć zamknięcie i nowy start przeszły. Bez sesji strony nie ma komu wysłać `prepareClose`, a zamknięcie i tak idzie (AD-14), więc ta ścieżka jest oczekiwana. Ma mieć wpis z powodem bez ostrzeżenia, a `noSession` przy zdrowej aplikacji ma zostać ostrzeżeniem.

## Reproduction

1. UM760, build z `8a33bf6`, Netflix w `Failed` po adopcji kiosku na `edge://newtab/` (jak w 3). Po 3 ta sama adopcja zwykle wraca na `startUrl`, więc `Failed` bez sesji daje tam brak `hello` albo `pageNavigateFailed` po nawigacji adopcji (AD-10, „Dokument spoza aplikacji”, „Dalej”); w teście host bez odpowiedzi strony po nawigacji.
2. Długie OK na kafelku, „Uruchom ponownie”.
3. Actual (odbiór epiki 7, S42, 2026-11-08 21:51:01Z): `warn pagePrepareCloseDropped reason=noSession`, `warn closeResolved outcome=dropped reason=noSession`, potem zwykły restart.
4. Expected: zamknięcie z powodem `noSession` bez `warn`, gdy aplikacja jest w `Failed` albo nie ma sesji strony z innego oczekiwanego powodu.

## Cause Hypothesis

Ścieżka zamknięcia traktuje każdy brak sesji strony jak nieudane dostarczenie i loguje go na `warn`, bez względu na stan aplikacji. Po 3 stan po adopcji się zmienia: AD-10 (2026-11-09) zostawia `Failed` bez sesji tylko na brak `hello` po nawigacji adopcji, więc ścieżka zostaje, ale rzadsza; wpis czeka na 3.

## Acceptance Criteria

1. **Zamknięcie z `Failed` bez sesji nie ostrzega**
   **Given** aplikacja `web` w `Failed` bez sesji strony
   **When** użytkownik wybiera „Zamknij” albo „Uruchom ponownie” z menu kafelka
   **Then** log ma `closeResolved` z powodem `noSession` na poziomie `info`, a proces kończy się zwykłym stopem
2. **Zdrowa aplikacja bez odpowiedzi dalej ostrzega**
   **Given** aplikacja `web` w `Foreground` albo `Background` z sesją, która nie odpowiada na `prepareClose`
   **When** zamknięcie mija termin albo sesja znika w jego trakcie
   **Then** log ma `warn` jak dziś
3. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction, and one covers each related case the fix touched
4. **Or: no change is needed, with proof**
   **Given** the reproduction after 3
   **When** it is run on the current code
   **Then** the warnings no longer appear on any path to `Failed` bez sesji, także po braku `hello` po nawigacji adopcji, with the evidence recorded in Notes — this supersedes 1–3

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R4
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S42
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja” → „Dokument spoza aplikacji”, „Dalej”), AD-14

## Notes

- Decision (2026-11-09 (auto), Sofia, replan po `f6a4398`): AD-10 dała `Failed` po adopcji dokumentu spoza aplikacji tylko przy braku `hello` albo błędzie nawigacji, na końcu `cdpReconnectTimeout`; reprodukcja i kryterium 4 wskazują tę ścieżkę. Kryteria 1–3 i zależność od 3 bez zmian.
