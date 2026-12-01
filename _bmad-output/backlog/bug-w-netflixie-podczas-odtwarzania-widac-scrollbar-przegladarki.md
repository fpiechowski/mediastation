---
id: 25
type: bug
title: "W Netflixie podczas odtwarzania widać scrollbar przeglądarki"
parent: none
covers: []
after: []
assignee: ""
refined: false
hitl: false
risk: low
severity: P3
---

# W Netflixie podczas odtwarzania widać scrollbar przeglądarki

## Description

Na ekranie odtwarzania Netflixa widać pasek przewijania przeglądarki. Pod telewizorem pasek ma być niewidoczny.

## Reproduction

1. Uruchom kafelek `netflix` i wybierz tytuł.
2. Na ekranie odtwarzania (`/watch`) patrz na prawą krawędź okna.
3. Actual: widać scrollbar przeglądarki. Expected: scrollbaru nie widać.

Do ustalenia w refine: czy pasek jest widoczny stale, czy po zmianie rozmiaru strony lub po pokazaniu kontrolek.

## Cause Hypothesis

Strona `/watch` albo runtime strony zostawia przewijanie dokumentu włączone, więc przeglądarka rysuje pasek. Hipoteza do sprawdzenia w refine, nie zalecana poprawka.

## Acceptance Criteria

Pełny opis w refine (`refine = true`). Szkic:

1. **Brak scrollbaru na `/watch`**
   **Given** ekran odtwarzania Netflixa
   **When** strona się wyświetla
   **Then** scrollbar przeglądarki nie jest widoczny
2. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** `dotnet test --filter "Category!=Desktop"` i testy `web/`
   **Then** nowy test pada na starej logice (czerwona asercja) i przechodzi po poprawce
3. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na bieżącym kodzie
   **Then** scrollbaru nie ma, dowód w Notes; zastępuje 1 i 2

## References

- parent — none
- source — web/page/drivers/netflix/driver.ts

## Notes

- Decision: bilet w backlogu, bez epiku (decyzja użytkownika, 2026-12-01).
- Sprawdzenie na prawdziwym Netflixie na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
