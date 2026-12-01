---
id: 25
type: bug
title: "W Netflixie podczas odtwarzania widać scrollbar przeglądarki"
parent: none
covers: []
after: []
assignee: ""
refined: true
hitl: false
risk: low
severity: P3
---

# W Netflixie podczas odtwarzania widać scrollbar przeglądarki

## Description

Na ekranie odtwarzania Netflixa widać pasek przewijania przeglądarki. Pod telewizorem pasek ma być niewidoczny.

## Reproduction

1. Uruchom kafelek `netflix` i wybierz tytuł.
2. Na ekranie odtwarzania (`/watch/<id>`) patrz na prawą krawędź okna.
3. Actual: widać scrollbar przeglądarki. Expected: scrollbara nie widać, także po pokazaniu paska kontrolek i po zmianie rozmiaru okna.

Środowisko: UM760, okno Edge pod telewizorem. Live checks są wyłączone, więc agent nie odtwarza tego na żywo. Dowodem jest test jednostkowy (kryterium 2).

## Cause Hypothesis

Strona `/watch` albo runtime strony zostawia przewijanie dokumentu włączone, więc przeglądarka rysuje pasek. Produkt nie ma dziś reguły, która ukrywa scrollbar: w `web/` nie ma odwołania do `scrollbar`, a runtime chowa tylko kursor (arkusz konstruowany w `web/page/runtime/idle-cursor.ts`). To hipoteza, nie zalecana poprawka.

## Acceptance Criteria

1. **Brak scrollbara na `/watch`**
   **Given** ekran odtwarzania Netflixa (`/watch/<id>`)
   **When** strona się wyświetla, także gdy pasek kontrolek jest pokazany
   **Then** dokument nie ma widocznego scrollbara przeglądarki
   **And** pasek kontrolek, panele i ring D-pad działają tak samo jak przed zmianą
2. **Test pada na starej logice**
   **Given** zestaw testów `web/`
   **When** biegnie `npm run contracts`, potem `npm test` w `web/`
   **Then** nowy test sprawdza, że na `/watch` obowiązuje reguła ukrywająca scrollbar dokumentu
   **And** test pada na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzi po poprawce
3. **Inne ekrany bez zmian**
   **Given** ekrany `/browse`, `/title`, `/search`
   **When** runtime się uruchamia
   **Then** reguła z kryterium 1 nie zmienia ich wyglądu, albo zmiana jest opisana w Notes z powodem
4. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na bieżącym kodzie
   **Then** scrollbara nie ma, a dowód leży w Notes; to zastępuje 1–3

## Verify

- W `web/`: `npm ci` (po zmianie lockfile), `npm run contracts`, `npm run typecheck`, `npm test`: zielone. Plan zapisuje nazwę czerwonego testu i komunikat jego asercji.
- `dotnet test --filter "Category!=Desktop"` raz: zielone, bez zmian w testach .NET.
- `npm run build:page`: bundle się buduje.
- Sprawdzenie na prawdziwym Netflixie na UM760: `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: skróty D-pad, ring, ukrywanie kursora, architektura i UX.
- Poza zakresem: scrollbary innych usług i wewnętrzne listy paneli (`overflow-y: auto`).

## References

- parent — none
- source — web/page/drivers/netflix/driver.ts
- pattern — web/page/runtime/idle-cursor.ts (arkusz konstruowany)

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
- Decision: dowodem jest czerwony test jednostkowy, bez przebiegu na żywo (auto, 2026-12-01).
- Decision: miejsce poprawki (runtime, driver Netflixa albo start Edge) wybiera budujący; bilet wymaga tylko wyniku z kryterium 1 (auto, 2026-12-01).
- Assumption: chodzi o scrollbar dokumentu `/watch`, nie o listy wewnątrz paneli (auto, 2026-12-01).
