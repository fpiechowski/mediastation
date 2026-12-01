---
id: 26
type: bug
title: "W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)"
parent: none
covers: []
after: []
assignee: ""
refined: false
hitl: false
risk: medium
severity: P2
---

# W Netflixie po wyborze profilu nie da się go zmienić (D-pad nie dochodzi do ikonki profilu, Back wraca do Home)

## Description

Po wyborze profilu w Netflixie użytkownik nie może go zmienić. Nawigacja D-pad nie dochodzi do ikonki profilu w górnym pasku strony. Back z przeglądania nie wraca do wyboru profilu, tylko do Home MediaStation.

## Reproduction

1. Uruchom kafelek `netflix` i wybierz profil.
2. Na ekranie przeglądania idź D-padem w górę, do górnego paska strony.
3. Actual: fokus nie dochodzi do ikonki profilu. Expected: fokus dochodzi do ikonki, a OK otwiera menu profilu.
4. Wciśnij Back na ekranie przeglądania.
5. Actual: wraca Home MediaStation. Expected: wybór profilu (reguła do rozstrzygnięcia w refine).

## Cause Hypothesis

Driver Netflixa nie uwzględnia ikonki profilu w celach D-pada górnego paska, a reguła Back kończy w Home zamiast wrócić do wyboru profilu. Hipoteza, nie zalecana poprawka.

## Acceptance Criteria

Pełny opis w refine (`refine = true`). Szkic:

1. **D-pad dochodzi do ikonki profilu**
   **Given** ekran przeglądania po wyborze profilu
   **When** D-pad w górę i w bok w górnym pasku
   **Then** fokus staje na ikonce profilu
2. **Back z przeglądania wraca do wyboru profilu**
   **Given** ekran przeglądania
   **When** Back
   **Then** strona pokazuje wybór profilu, a nie Home MediaStation (reguła do potwierdzenia w refine)
3. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** `dotnet test --filter "Category!=Desktop"` i testy `web/`
   **Then** nowe testy padają na starej logice i przechodzą po poprawce
4. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na bieżącym kodzie
   **Then** oba zachowania już są poprawne, dowód w Notes; zastępuje 1–3

## References

- parent — none
- source — web/page/drivers/netflix/driver.ts
- tests — web/page/drivers/netflix/back.test.ts

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Open question: co dokładnie robi Back na ekranie przeglądania (wybór profilu czy Home); rozstrzyga refine.
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
