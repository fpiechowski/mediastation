---
id: 14
type: story
title: "Klawisze OSK mają kształt poziomej kapsuły, nie elipsy"
parent: epic-osk
covers: [R3, R4]
after: [16]
refined: true
hitl: false
risk: low
---

# Klawisze OSK mają kształt poziomej kapsuły, nie elipsy

## Description

Na odbiorze UM760 użytkownik odrzucił kształt klawiszy: rysują się jako elipsy, a mają być poziomą kapsułą, czyli prostokątem z półokręgami na krótszych bokach (DW-269). DESIGN już tego chce (`osk-key` z `{rounded.full}`, „klawisze-pigułki”), więc wymaganie R3 się nie zmienia, a okno WPF łamie je przy przeniesieniu promienia `9999px` z CSS: WPF przycina promień osobno w każdej osi, więc wychodzi elipsa. Kształt bierze się z jednego miejsca, słownika tokenów XAML z wpisu 4.

## Requirements

Verify: test w `dotnet test` mierzy kształt wyrenderowanego klawisza i pada na elipsie; na bieżącej maszynie zrzut otwartej OSK nad Netflixem w planie; ocena wyglądu należy do następnego odbioru na UM760.

1. **Każdy klawisz to pozioma kapsuła** (R3)
   **Given** otwarta OSK w warstwie liter, w warstwie „123” i z rzędem wariantów
   **When** okno się rysuje w skali sceny bieżącej maszyny
   **Then** każdy klawisz (litera, „Usuń”, „123”, „Spacja”, „Gotowe”, wariant) ma proste dłuższe boki i krótsze boki zaokrąglone półokręgiem o promieniu równym połowie wysokości klawisza, w obu osiach ten sam
2. **Ramka fokusu ma ten sam kształt** (R4)
   **Given** fokus na dowolnym klawiszu
   **When** `focus-pill` się rysuje
   **Then** ramka obiega kapsułę klawisza bez elipsy i bez odstających rogów
3. **Jedno źródło kształtu**
   **Given** słownik tokenów XAML i frontmatter `DESIGN.md`
   **When** biegnie test słownika
   **Then** kształt klawisza wynika z tokenu `{rounded.full}` i wysokości klawisza w jednym miejscu słownika, pliki okna nie mają literału promienia, a test słownika względem DESIGN (dziś przypina `OskKeyRadius` do `9999`) sprawdza tę regułę zamiast surowej wartości
4. **Test pada na elipsie**
   **Given** `dotnet test`
   **When** biegnie test kształtu wyrenderowanego klawisza dla klawisza litery, szerokiego klawisza i wariantu
   **Then** pada na dzisiejszym kodzie (promień w osi X większy niż połowa wysokości) i przechodzi po zmianie

## Boundaries

- Must not change: wymiary klawiszy, układ panelu, kolory, font i promień panelu (`{rounded.tile}`).
- Must not change: zaokrąglony region okna OSK, chyba że wpis 18 go zmienił; ten wpis go nie dotyka.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R3, R4
- design — _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md, `osk-key`, `focus-pill`, Rounded (`{rounded.full}`)
- mockup — _bmad-output/initiative-mediastation-mvp/ux-mediastation/mockups/key-netflix-search-osk.html
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-269
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, werdykt użytkownika

## Notes

- Decision (2026-11-15 (auto), Sofia): ryzyko `low`: sam wygląd, bez wpływu na wpisywanie. Wpis nie czeka na Sally, bo DESIGN już opisuje pigułkę; zmienia się tylko to, jak okno przenosi token.
- Decision (2026-11-15 (auto), Sofia): `after` na 16, bo wpisy 15, 16 i 18 też zmieniają okno OSK; jeden tor, kształt na końcu.
