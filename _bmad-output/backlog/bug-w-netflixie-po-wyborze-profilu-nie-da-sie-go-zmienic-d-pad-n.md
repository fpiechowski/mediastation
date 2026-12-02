---
id: 26
type: bug
title: "W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P2
tracker_id: "MED-11"
remote: "nimbalyst://MED-11"
tracker_status: in-progress
---

# W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)

## Description

Po wyborze profilu w Netflixie użytkownik nie może go zmienić pilotem. D-pad nie dochodzi do ikonki profilu w górnym pasku strony. Back z ekranu przeglądania nie wraca do wyboru profilu, tylko do Home MediaStation. Po poprawce pilotem da się dojść do wyboru profilu bez myszy.

## Reproduction

1. Uruchom kafelek `netflix` i wybierz profil.
2. Na ekranie przeglądania idź D-padem w górę, do górnego paska strony.
3. Actual: fokus staje na odnośnikach `nav-*`, ikonie i polu wyszukiwania, ale nie na ikonie profilu. Expected: pilotem da się otworzyć menu profilu i wybrać zmianę profilu.
4. Wciśnij Back na ekranie przeglądania.
5. Actual: wraca Home MediaStation. To jest reguła obecna: `browse` ma `root: true`, więc driver odpowiada `false` na Back.

Środowisko: UM760. Live checks są wyłączone, więc agent nie odtwarza tego na żywo. Dowodem są testy na fixture'ach.

## Cause Hypothesis

To nie jest przypadkowy brak, tylko zapisana reguła. Architektura (`architecture-mediastation.md`, „Nagłówek i wyszukiwarka”) mówi, że logo, dzwonek, profil dzieci i menu profilu nie są celem pilota, bo otwierają popupy bez celów (pomiar). Back na `browse` oddaje sterowanie do Home przez `root: true` (`driver.ts`, `SCREENS`). Hipoteza: brak drogi do zmiany profilu to luka tych dwóch reguł razem. Nie jest to zalecana poprawka.

## Acceptance Criteria

1. **Pilotem da się dojść do zmiany profilu**
   **Given** ekran przeglądania po wyborze profilu
   **When** użytkownik idzie D-padem w górę do nagłówka, w prawo do ikony profilu (ostatni cel rzędu nagłówka) i wciska OK
   **Then** driver nie klika ikony, tylko woła `navigate('/ProfilesGate')` raz, a `actionResult` to `header`
   **And** potem działa obecny ekran `profiles` bez zmian (AD-6, „Nagłówek i wyszukiwarka”); nie ma nowego komunikatu, metody CDP ani zmiany kontraktu
2. **Back na `browse` zostaje Home**
   **Given** ekran przeglądania (`browse`) albo wyboru profilu (`profiles`)
   **When** użytkownik wciska Back
   **Then** driver odpowiada `false`, więc sterowanie wraca do Home MediaStation (AD-6, „Reguła Back”)
   **And** `back.test.ts` pilnuje `false` dla `browse` i `profiles`
3. **Reszta nawigacji bez zmian**
   **Given** fixture'y `browse`, `search`, `title`, `modal`, `watch`
   **When** biegną testy `focus-header.test.ts`, `back.test.ts` i pozostałe testy drivera
   **Then** wszystkie przechodzą, a reguły dla logo, dzwonka i profilu dzieci nie zmieniają się; tylko ikona profilu wychodzi z listy `FORBIDDEN`
4. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `npm run contracts`, `npm test` w `web/` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowy test w `focus-header.test.ts` pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po poprawce
   **And** test sprawdza: ikona profilu nie jest na liście `FORBIDDEN`; → z ikony wyszukiwania daje ring na ikonie profilu; OK woła `navigate('/ProfilesGate')` raz i nie woła `click()`

## Verify

- W `web/`: `npm ci` (po zmianie lockfile), `npm run contracts`, `npm run typecheck`, `npm test`: zielone. Plan zapisuje nazwy czerwonych testów i komunikaty ich asercji.
- Testy na fixture'ach: `focus-header.test.ts` (ikona poza `FORBIDDEN`, → z ikony wyszukiwania daje ring na ikonie profilu, OK woła `navigate('/ProfilesGate')` raz bez `click()`) i `back.test.ts` (`false` dla `browse` i `profiles`).
- `dotnet test --filter "Category!=Desktop"` raz: zielone.
- `npm run build:page`: bundle się buduje.
- Sprawdzenie na prawdziwym Netflixie na UM760: `not-applicable`, powód `live checks off`. Best-effort i część odbioru epiki na UM760: (a) `location.assign` zamiast `Page.navigate`, (b) ikona profilu na bieżącym Netflixie. Gdy bramka `/ProfilesGate` nie istnieje, powstaje nowy bilet z adresem `/profiles`.

## Boundaries

- Must not change: skróty D-pad poza nagłówkiem i Back na `watch`, `search`, `title`, `modal`; ukrywanie kursora; reguły dla logo, dzwonka i profilu dzieci.
- Poza zakresem: zarządzanie profilami (dodawanie, edycja), profil dzieci, cele w popupie menu profilu, osobny skrót.

## References

- parent — none
- source — web/page/drivers/netflix/driver.ts (`HEADER_ITEMS`, `SCREENS`, `onBack`)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-6 („Nagłówek i wyszukiwarka”, „Reguła Back”; commit 921cc30)
- ux — EXPERIENCE (Sally, 2026-12-02), droga zmiany profilu
- tests — web/page/drivers/netflix/back.test.ts, web/page/drivers/netflix/focus-header.test.ts

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Decision: dowodem są testy na fixture'ach, bez przebiegu na żywo (auto, 2026-12-01).
- Decision: ikona profilu jest ostatnim celem rzędu nagłówka; na OK driver woła `navigate('/ProfilesGate')`, bez kliknięcia (pomiar 2026-10-31 na UM760); bez nowego komunikatu i zmiany kontraktu. Odrzucone: cele w popupie (niezmierzony) i osobny skrót (zmiana kontraktu) (AD-6, commit 921cc30; auto, 2026-12-02).
- Decision: Back na `browse` zostaje Home MediaStation; `browse` i `profiles` zostają `root`. Back na bramce otwartej z nagłówka też daje Home (AD-6, „Reguła Back”; auto, 2026-12-02).
- Decision: bilet ma `refined: true`; kryterium „zmiana niepotrzebna” odpada, bo droga dziś nie istnieje (auto, 2026-12-02).
- Not measured: `location.assign` zamiast `Page.navigate` i ikona na bieżącym Netflixie. Sprawdza to odbiór na UM760; gdy bramka nie istnieje, powstaje nowy bilet z adresem `/profiles` (AD-6; 2026-12-02).
- Open questions z 2026-12-01 zamknięte decyzjami wyżej (auto, 2026-12-02). EXPERIENCE aktualizuje Sally (EXPERIENCE (Sally, 2026-12-02)); ten bilet go nie zmienia.
