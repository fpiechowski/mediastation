---
id: 15
type: story
title: "Po zamknięciu OSK kursor nie uruchamia podglądu pod sobą"
parent: epic-osk
covers: [R14, R5]
after: [18]
refined: true
hitl: false
risk: medium
---

# Po zamknięciu OSK kursor nie uruchamia podglądu pod sobą

## Description

Na odbiorze UM760 (S22, S27, DW-263) kursor po zamknięciu OSK nad Netflixem został w miejscu, w którym stał w oknie OSK, czyli nad miniaturką wyników, a Netflix uruchomił jej podgląd; z pilota da się go odsunąć tylko żyroskopem. EXPERIENCE nie przewiduje wskaźnika w Netflixie („Bez myszy, kursor ukryty”; Pointer: Netflix — D-pad), więc po zamknięciu OSK kursor nie może niczego najeżdżać (R14). Ograniczenie kursora do okna OSK w czasie wpisywania (R5) zostaje. Wpis czeka na 18, bo oba zmieniają drogę wskaźnika w oknie OSK.

## Requirements

Verify: `dotnet test` pokrywa każde zamknięcie OSK nad aplikacją `web` i nad `moonlight`/`native`; na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` mierzy pozycję i widoczność kursora po zamknięciu i brak podglądu pod nim.

1. **Po zamknięciu OSK nad Netflixem kursor niczego nie najeżdża** (R14)
   **Given** otwarta OSK nad wyszukiwarką Netflixa, kursor w oknie OSK nad miejscem, gdzie po zamknięciu będą karty wyników
   **When** OSK zamyka się przez „Gotowe”, Back, Keyboard, `textFocus{false}` albo Home i powrót
   **Then** po zamknięciu żadna karta nie uruchamia podglądu, a kursor jest ukryty albo stoi poza treścią strony; fokus D-pada jest tam, gdzie dziś (na wynikach)
2. **Wskaźnik dozwolony zostaje bez zmian** (R14, R5)
   **Given** OSK z celem `foreground` nad aplikacją `moonlight` albo `native`, gdzie `apps.json` dopuszcza wskaźnik
   **When** OSK się zamyka
   **Then** kursor jest widoczny i w tym miejscu, w którym był, jak przed zmianą
3. **Ograniczenie w OSK bez zmian** (R5)
   **Given** otwarta OSK
   **When** kursor się porusza
   **Then** clip równa się oknu OSK, a fokus idzie pod kursor, jak w 8.6; ponowne otwarcie OSK przywraca kursor tam, gdzie da się nim wybierać klawisze
4. **Testy i kontrola pokrywają zmianę**
   **Given** `dotnet test` i `tools/check-osk-netflix.ps1`
   **When** biegną
   **Then** test pada na dzisiejszym kodzie (kursor zostaje nad treścią po zamknięciu) i przechodzi po zmianie; kontrola na bieżącej maszynie zapisuje pozycję i widoczność kursora (`GetCursorInfo`) po „Gotowe” i po Back, a brak podglądu mierzy z zewnątrz strony (zrzut ekranu i stan karty odczytany przez kontrolę, bez zmiany `web/page`), ze zrzutem w planie i z zerem `oskWindowActivated`; nie dotyczy pola Netflixa tylko z przyczyn spoza kodu wymienionych we wpisie 4

## Boundaries

- Must not change: fokus pod kursorem, clip i połykanie kliku poza oknem w trybie `osk` (R5, DW-220, DW-22).
- Must not change: wskaźnik w `app` + `moonlight` i `native` według `apps.json`.
- Must not change: WindowManager zostaje jedynym kodem, który zmienia widoczność i foreground okien (AD-15); kursor to nie okno, ale gdy wybrana droga wymaga zmiany reguły wskaźnika w AD-8, budowa kończy się `blocked` z pytaniem dla Winstona.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R14, R5
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Wejście, Interaction Primitives → Pointer
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (wskaźnik, `clipHwnd`), AD-9 („Wskaźnik”)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-263
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-um760-acceptance.md, S22, S27 (uwaga 2)

## Notes

- Decision (2026-11-15 (auto), Sofia): ryzyko `medium`: zmiana dotyczy wskaźnika po każdym zamknięciu OSK; błąd psuje przeglądanie Netflixa, ale nie tekst ani prywatność.
- Decision (2026-11-15 (auto), Sofia): sposób (ukrycie kursora, odsunięcie go poza treść albo inny) wybiera budowa; plan zapisuje wybór i powód. EXPERIENCE już mówi „kursor ukryty”, więc wpis nie czeka na Sally.
- Note: użytkownik powiedział, że ograniczenie do ramki OSK „nie jest takie potrzebne”; nie prosił o jego usunięcie, więc R5 zostaje, a usunięcie clipu byłoby zmianą wymagań do decyzji w następnym odbiorze.
