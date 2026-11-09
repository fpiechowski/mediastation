---
id: 4
type: bug
title: "Na `/watch` załadowanym z adresu strona nie wysyła faktów `playback` ani `media`"
parent: epic-netflix-stabilization
covers: [R3]
after: [1]
refined: true
hitl: false
risk: medium
severity: P2
---

# Na `/watch` załadowanym z adresu strona nie wysyła faktów `playback` ani `media`

## Description

Fakt `playback` karmi tytuł na kafelku (R14 epiki 7) i karty do oceny (AD-12, epic-do-oceny). Na `/watch` otwartym z adresu (reload, adopcja, `page-error`, bezpośredni link) strona nie wysyła ani `playback`, ani `media`, więc po każdym cichym reloadzie kafelek traci tytuł, a odcinek nie zostawia śladu dla „Do oceny”. Fakty mają iść na każdej trasie do `/watch`.

## Reproduction

1. UM760, zalogowany Netflix.
2. `/watch/<id>` otwarty przez `location.assign` (kroki 2–8 `tools/check-netflix-pause.ps1`) albo przez reload dokumentu `/watch`.
3. Actual (DW-135, story 7.29, 2026-11-06): w każdym przebiegu kontroli pauzy tego dnia brak `pagePlayback` i `pageMedia` dla kroków 2–8; sonda tylko-boolean: `videoMetadata` ma 1 wpis, ale id z adresu nie jest jego kluczem (`idIsKey: false`). Na `/watch` przez `history.pushState` w dokumencie `/browse` (krok 9c2) klucz pasuje i fakty idą od razu.
4. Expected: na obu trasach `pagePlayback` z `title`, `kind`, `seriesId`, `position`, `duration` i `pageMedia`.

## Cause Hypothesis

Driver szuka metadanych odtwarzacza po id z adresu, a Netflix po załadowaniu z adresu podmienia adres na id odcinka, podczas gdy metadane zostają pod id żądanym (DW-135). Fallback z DOM jest zakazany (DW-99), więc metadane trzeba znaleźć w modelu odtwarzacza bez zależności od id z adresu.

## Acceptance Criteria

1. **Fakty idą na `/watch` z adresu**
   **Given** dokument `/watch` załadowany z adresu, w którym id z adresu nie jest kluczem metadanych odtwarzacza
   **When** odcinek gra albo stoi
   **Then** strona wysyła `playback` z `title` serialu przy odcinku, `seriesId`, `position`, `duration` i `media`, tak jak na trasie z `/browse`
2. **Trasa z `/browse` się nie zmienia**
   **Given** `/watch` otwarty z karty w dokumencie `/browse`
   **When** odcinek gra
   **Then** fakty są takie jak dziś (S13, S14 odbioru epiki 7)
3. **Brak modelu nie udaje faktu**
   **Given** model odtwarzacza bez wpisu pasującego do odtwarzanego `<video>`
   **When** strona sprawdza fakty
   **Then** nie wysyła `playback` z cudzymi metadanymi, a host dostaje to samo co dziś przy braku modelu
4. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a Vitest test on a sanitized fixture that fails on the defect and passes on the fix covers the address route, and one covers each related case the fix touched
5. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** facts already go on the address route, with the evidence recorded in Notes — this supersedes 1–4

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R3
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-135, DW-99
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-7, AD-12
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-kafelek-po-wyjsciu-z-watch-na-browse-nie-mowi-wstrzymane-gdy-plan.md

## Notes

- Decision (2026-11-09 (auto), Sofia): DW-135 wchodzi do tej epiki, bo reload po adopcji (S29 powtórzenie, `pageReloaded trigger=adoption`) idzie tą trasą, a epic-do-oceny potrzebuje faktów z każdego odcinka.
