---
id: 14
type: bug
title: "Panel dźwięku i napisów, którego Netflix nie zamknął, wraca z ringiem i pochłania Back"
parent: epic-netflix-stabilization
covers: [R6]
after: []
refined: true
hitl: false
risk: medium
severity: P2
---

# Panel dźwięku i napisów, którego Netflix nie zamknął, wraca z ringiem i pochłania Back

## Description

Od 12.9 Back (i wyjście z aplikacji) zamyka panel dźwięku i napisów Netflixa niezaufanymi zdarzeniami opuszczenia, a driver chowa panel na czas oczekiwania. Gdy Netflix tych zdarzeń nie obsłuży albo nie dokończy zamknięcia (Home → pauza → minimalizacja, dławienie klatek w ukrytym oknie), panel po ok. 2 s znów dostaje ring, a każde następne Back jest pochłaniane w takim oknie. Użytkownik widzi panel, z którego pilotem nie da się wyjść (W5), albo po powrocie z Home panel z ringiem, którego nie otwierał (W8). Panel, który przeżył zamknięcie, ma być traktowany jak nieudane zamknięcie: bez ringu z powrotem i z Back, które nie ginie. Przy okazji zamknięcie panelu zaplanowane przy pauzie dostaje termin, żeby później nie zamykało panelu otwartego fizyczną myszą (F2.18).

## Reproduction

1. `master` `6b291b9`, Vitest na fixture'ze odtwarzacza z otwartym panelem (`watch-audio-subtitle.html`).
2. ↓ otwiera panel z ringiem; Back; fixture nie usuwa panelu po zdarzeniach opuszczenia.
3. Actual (retro F2.5, logika potwierdzona w źródle): po czasie oczekiwania panel znów ma ring, a kolejne Back trafia w to samo okno i nie przechodzi dalej.
4. Osobno (F2.18): pauza przy otwartym panelu planuje zamknięcie panelu bez terminu; panel otwarty później myszą zostaje przez nie zamknięty.
5. Expected: panel, który nie zniknął, nie wraca z ringiem, Back przechodzi dalej; zaplanowane zamknięcie wygasa.

## Cause Hypothesis

Synchronizacja panelu po czasie oczekiwania widzi panel w DOM i ringuje go jak świeżo otwarty, bo nie pamięta, że zamknięcie zostało już wysłane. Zamknięcie zaplanowane przy pauzie celowo nie ma terminu (łatka przeglądu 12.9), więc działa na każdy następny panel.

## Acceptance Criteria

1. **Nieudane zamknięcie nie oddaje ringu**
   **Given** otwarty panel z ringiem, którego Netflix nie usuwa po zdarzeniach opuszczenia
   **When** użytkownik naciska Back
   **Then** po czasie oczekiwania panel nie dostaje ringu z powrotem, a ring wraca do kontekstu odtwarzacza według tabeli kontekstów EXPERIENCE
2. **Back nie ginie**
   **Given** ten sam panel po nieudanym zamknięciu
   **When** użytkownik naciska Back drugi raz
   **Then** Back działa jak poza panelem (tabela Back w EXPERIENCE), a nie jest pochłaniany
3. **Wyjście z aplikacji przy otwartym panelu (W8)**
   **Given** otwarty panel i Home (pauza drivera, minimalizacja)
   **When** użytkownik wraca do Netflixa, a panel nie został usunięty
   **Then** panel nie ma ringu, którego użytkownik nie otworzył, OK wznawia odcinek (W8), a Back działa jak poza panelem (tabela Back)
4. **Zamknięcie zaplanowane przy pauzie wygasa**
   **Given** pauza przy otwartym panelu, po której minął termin zaplanowanego zamknięcia
   **When** panel zostaje otwarty myszą
   **Then** driver go nie zamyka
5. **Udane zamknięcie bez zmian**
   **Given** panel, który Netflix usuwa po zdarzeniach opuszczenia
   **When** użytkownik naciska Back
   **Then** zachowanie W5 i W7 jest jak po 12.9
6. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** Vitest cases that fail on `6b291b9` and pass on the fix cover criteria 1–4; `npm run contracts`, `npm run typecheck`, `npm test` are green; a live `tools/check-netflix-dpad.ps1` exits 0 (or 2 with `noGate`/`promptGaps`/`loginGap`) on the current machine with step 14c (↓ opens the panel, Back closes it) without new problems
7. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run as a Vitest case on the current code
   **Then** the panel already stays without the ring and Back passes, with the evidence in Notes — this supersedes 1–6

## Boundaries

- Mapowanie klawiszy W1–W10 i tabela kontekstów bez zmian; lista zaufanych klawiszy AD-1 bez zmian.
- Żywy przebieg nie zmienia wyboru napisów ani dźwięku na koncie (W4 i DW-181 idą do J5 odbioru).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R6
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md, F2.5, F2.18, Action items N4
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → „Odtwarzacz Netflixa (`watch`)” (tabela kontekstów, W5, W7, W8), tabela Back, J5
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/story-pilotem-dochodze-na-odtwarzaczu-netflixa-do-napisow-i-jezyka-plan.md

## Notes

- Decision (2026-11-10 (auto), Sofia): sposób obsługi nieudanego zamknięcia (wykluczenie z ringu, jedna powtórka zdarzeń opuszczenia albo przepuszczenie Back) i długość terminu zaplanowanego zamknięcia wybiera budowa; kryteria opisują tylko skutek.
- Retro wskazuje miejsca: `web/page/drivers/netflix/driver.ts` (`closePanel`, `syncPanel`, `panelDismiss`, `PANEL_WAIT_MS`), test `watch-panel.test.ts`.
