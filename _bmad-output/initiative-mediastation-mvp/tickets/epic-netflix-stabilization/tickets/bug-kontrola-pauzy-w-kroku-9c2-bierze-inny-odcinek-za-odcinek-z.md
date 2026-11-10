---
id: 13
type: bug
title: "Kontrola pauzy w kroku 9c2 bierze inny odcinek za odcinek z kroku 2"
parent: epic-netflix-stabilization
covers: [R1]
after: []
refined: true
hitl: false
risk: medium
severity: P2
---

# Kontrola pauzy w kroku 9c2 bierze inny odcinek za odcinek z kroku 2

## Description

Krok 9c2 `tools/check-netflix-pause.ps1` otwiera tytuł z karty `/browse` i sprawdza, czy gra ten sam odcinek co w kroku 2, zanim przywróci pozycję konta (DW-169, DW-183). Długość z kroku 2 jest zaokrąglana do sekundy, a porównanie ma tolerancję ±1 s, więc odcinki różniące się o ok. 1,5 s wychodzą jako ten sam, a seek na obcy odcinek zostaje na prawdziwym koncie. Gdy kontrola rozpozna inny odcinek, ten odcinek zdążył już grać i zostawia na koncie przesuniętą pozycję. Kontrola biegnie w S2 odbioru na koncie użytkownika, więc ma rozpoznawać odcinek jedną regułą i nie zostawiać obcej pozycji.

## Reproduction

1. `master` `6b291b9`; samotest albo odczyt logiki 9c2.
2. Odcinek z kroku 2 trwa np. 2580,4 s, odcinek otwarty z karty w 9c2 trwa 2581,8 s.
3. Actual (retro F2.4, odczyt źródła): zaokrąglona długość z kroku 2 mieści się w ±1 s od drugiej, wynik `same`, seek na pozycję konta w obcym odcinku.
4. Actual (prawdopodobne): przy wyniku `other` drugi odcinek grał już od punktu wznowienia Netflixa i ta pozycja zostaje na koncie.
5. Expected: odcinki różne są rozpoznane jako różne; przy innym odcinku konto nie ma przesuniętej pozycji.

## Cause Hypothesis

Dwie budowy liczą długość różnie: 12.2 zapisuje ją zaokrągloną, 12.10 porównuje z tolerancją, która zakłada pełną precyzję. Przy `other` kontrola czyta odcinek dopiero po tym, jak zaczął grać.

## Acceptance Criteria

1. **Różne odcinki są różne**
   **Given** odcinek z kroku 2 i odcinek otwarty w 9c2, różniące się długością o 1–1,5 s (albo innym kluczem, jeśli budowa go użyje)
   **When** krok 9c2 je porównuje
   **Then** wynik to inny odcinek: luka kroku z powodem, bez seeka (DW-183)
2. **Ten sam odcinek bez zmian**
   **Given** ten sam odcinek w obu krokach
   **When** krok 9c2 je porównuje
   **Then** wynik to ten sam odcinek, a przywrócenie pozycji idzie jak dziś; nieznana długość jak dziś
3. **Inny odcinek nie zostawia pozycji na koncie**
   **Given** wynik „inny odcinek”
   **When** krok 9c2 się kończy
   **Then** pozycja tego odcinka na koncie jest taka jak przed jego otwarciem (nie zagrał albo pozycja wróciła), a raport nazywa, co zrobiono
4. **Tests cover the condition found and fixed**
   **Given** `tools/check-netflix-pause.ps1 -SelfTest` in PS 5.1 and PS 7
   **When** it runs
   **Then** new cases for criteria 1–3 fail on `6b291b9` where the defect shows and pass on the fix, all cases exit 0, and the merge checks in `_bmad/custom/fp-orchestrator.toml` are green
5. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run as a self-test case on the current code
   **Then** the episodes are already told apart and no position is left, with the evidence in Notes — this supersedes 1–4

## Boundaries

- Kroki pauzy, Home, zamknięcia i przywracanie pozycji w innych krokach bez zmian; kod wyjścia przy luce bez zmian (DW-183).
- Bez zmian w produkcie (driver, PageRuntime): to zmiana kontroli.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R1, Constraints (konto Netflix)
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md, F2.4, Action items N3, Decision records 3
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-166, DW-169, DW-183
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/story-refactor-sweep-plan.md
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-kontrola-pauzy-konczy-sie-porazka-przywrocenie-pozycji-1947-plan.md

## Notes

- Decision (2026-11-10 (auto), Sofia): bez żywego przebiegu kontroli pauzy w tej budowie. Każdy przebieg przesuwa pozycję na prawdziwym koncie (DW-166), a użytkownik chce to ograniczać; dowodem są samotesty, a żywy przebieg daje S2 odbioru. Gdyby budowa nie mogła udowodnić kryterium 3 samotestem, kończy z `Status: blocked` i pytaniem pod `Open`; żywego przebiegu pauzy nie robi.
- Decision (2026-11-10 (auto), Sofia): retro F2.4 opisuje skutek `other` jako prawdopodobny; budowa potwierdza go w logu `netflix-pause-evidence-20261110-133137` albo samotestem, zanim zmieni kod dla kryterium 3.
- Retro wskazuje miejsca: `check-netflix-pause.ps1` l.1557 (zaokrąglenie `chosenDuration`), l.125 i l.320 (porównanie ±1 s); id filmu z sesji odtwarzacza od 12.4 jako możliwy drugi klucz.
