---
id: 8
type: bug
title: "Wyniki wyszukiwania Netflixa nie dają `screen search`"
parent: epic-netflix-stabilization
covers: [R5]
after: [5]
refined: true
hitl: false
risk: medium
severity: P3
---

# Wyniki wyszukiwania Netflixa nie dają `screen search`

## Description

W odbiorze epiki 7 użytkownik wszedł D-padem w wyniki wyszukiwania, a log nie ma ani jednego `pageScreen search`. Ekran `search` decyduje o regule Back (powrót na `browse`, R4 epiki 7) i jest punktem wejścia `epic-osk` (J3), więc strona ma go zgłaszać za każdym razem, gdy wyniki są na ekranie.

## Reproduction

1. UM760, build z `8a33bf6`, Netflix na `browse`.
2. D-padem w górę na nagłówek, na pole wyszukiwania, OK; wyniki wyszukiwania na ekranie.
3. Actual (odbiór epiki 7, S9, okno 17:41:01Z – 17:44:50Z, 2026-11-08): `pageActionDelivered right` 135, `down` 24, `pageScreen modal` 2, `pageTextFocus active=true` 1 (17:43:58Z), `pageScreen search` 0; użytkownik: „wszystko działa”, był na stronie z wynikami. W S11 (17:46:57Z – 17:47:02Z) Back z wyszukiwania na `browse` był obsłużony.
4. Expected: `pageScreen search` co najmniej raz, gdy wyniki są na ekranie.

## Cause Hypothesis

Rozpoznanie ekranu budzi się tylko na mutacji `childList` (DW-84); przejście na `/search?q=` bez takiej mutacji (sam adres przez `history.pushState`, zmiana klasy albo tekstu w miejscu) zostawia stary ekran. Możliwe też, że okno logu S9 nie objęło chwili zgłoszenia (DW-158), bo S11 pokazuje obsłużony Back z wyszukiwania.

## Acceptance Criteria

1. **Wyniki dają `search` bez mutacji drzewa**
   **Given** strona `browse`, a potem `/search?q=` z wynikami, przy przejściu bez mutacji `childList`
   **When** wyniki są na ekranie
   **Then** strona zgłasza `screen{name:"search"}` raz dla tego przejścia
2. **Inne przejścia bez zmian**
   **Given** zwykłe przejścia między `browse`, `modal`, `title`, `watch`
   **When** strona je rozpoznaje
   **Then** sekwencja `pageScreen` jest taka jak w kontroli D-pada dziś, bez dodatkowych zgłoszeń tego samego ekranu
3. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a Vitest test that fails on the defect and passes on the fix covers the reproduction, and one covers each related case the fix touched
4. **Or: no change is needed, with proof**
   **Given** the S9 log read over a wider window and a live step 11 of `tools/check-netflix-dpad.ps1`
   **When** they are read
   **Then** `pageScreen search` is there and S9 missed it only through its log window (DW-158), recorded in Notes — this supersedes 1–3

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R5
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S9, S11
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-84, DW-158
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-6, AD-7
