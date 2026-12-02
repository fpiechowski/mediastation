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
tracker_id: "MED-11"
remote: "nimbalyst://MED-11"
tracker_status: backlog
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
   **When** użytkownik używa tylko D-pada i OK
   **Then** dochodzi do wyboru profilu (ekran `profiles`) bez myszy
   **And** droga i jej mechanizm (ikona profilu z menu albo inna) są zapisane w decyzji architektury (patrz Notes, `Open question` 1)
2. **Back jest przewidywalny**
   **Given** ekran przeglądania
   **When** użytkownik wciska Back
   **Then** skutek jest zapisany w architekturze i w EXPERIENCE: Home MediaStation (dziś) albo wybór profilu
   **And** test `back.test.ts` pilnuje tej reguły
3. **Reszta nawigacji bez zmian**
   **Given** fixture'y `browse`, `search`, `title`, `modal`, `watch`
   **When** biegną testy `focus-header.test.ts`, `back.test.ts` i pozostałe testy drivera
   **Then** wszystkie przechodzą, a reguły dla logo, dzwonka i profilu dzieci nie zmieniają się poza tym, co wskazuje decyzja z kryterium 1
4. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `npm run contracts`, `npm test` w `web/` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowy test pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po poprawce
5. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na bieżącym kodzie
   **Then** droga do zmiany profilu już istnieje, a dowód leży w Notes; to zastępuje 1–4

## Verify

- W `web/`: `npm ci` (po zmianie lockfile), `npm run contracts`, `npm run typecheck`, `npm test`: zielone. Plan zapisuje nazwy czerwonych testów i komunikaty ich asercji.
- `dotnet test --filter "Category!=Desktop"` raz: zielone.
- `npm run build:page`: bundle się buduje.
- Sprawdzenie na prawdziwym Netflixie na UM760: `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: skróty D-pad poza nagłówkiem i Back na `watch`, `search`, `title`, `modal`; ukrywanie kursora.
- Poza zakresem: zarządzanie profilami (dodawanie, edycja), profil dzieci.

## References

- parent — none
- source — web/page/drivers/netflix/driver.ts (`HEADER_ITEMS`, `SCREENS`, `onBack`)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, „Nagłówek i wyszukiwarka”
- tests — web/page/drivers/netflix/back.test.ts, web/page/drivers/netflix/focus-header.test.ts

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Decision: dowodem są testy na fixture'ach, bez przebiegu na żywo (auto, 2026-12-01).
- Decision: bilet zostaje `refined: false`, bo obie części zmieniają regułę zapisaną w architekturze (menu profilu poza celami, `browse` jako korzeń dla Back). Refine nie zmienia architektury; bilet czeka na decyzję właściciela architektury (auto, 2026-12-01).
- Open question: 1) Jak pilot dochodzi do zmiany profilu: ikona profilu jako cel D-pada z celami w popupie, osobny skrót, czy adres Netflixa do wyboru profilu? Wymaga pomiaru popupu i zmiany AD „Nagłówek i wyszukiwarka”. 2) Czy Back na `browse` zostaje Home MediaStation (dziś, EXPERIENCE: „Back z korzenia aplikacji”). Rekomendacja: Back zostaje; zmiana profilu idzie drogą z pytania 1.
