---
type: epic
title: "Odtwarzacz Netflixa pilotem: pasek kontrolek"
parent: initiative-mediastation-mvp
covers: [CAP-8]
after: []
assignee: ""
refined: false
risk: medium
---

# Odtwarzacz Netflixa pilotem: pasek kontrolek

## Description

CAP-8 na odtwarzaczu: dziś na `watch` ring nie chodzi po kontrolkach odtwarzacza (play, następny odcinek, głośność, przewijanie, odcinki), a ↓ otwiera od razu panel dźwięku i napisów (DW-198). Kierunek docelowy UX jest w EXPERIENCE („Kierunek docelowy: pasek kontrolek odtwarzacza”): ↓ pokazuje pasek kontrolek z ringiem, a OK otwiera panel kontrolki; zostają klawisze oglądania, nakładka, przycisk pominięcia oraz W3, W4, W8 i W9, a zmieniają się W1, część W2, W5, W6 (miejsce paska w łańcuchu), W7, W10 i J5. Ta sama gałąź `watch` drivera daje dziś przyciskowi pominięcia pierwszeństwo przed nakładką przerywającą, wbrew EXPERIENCE W6 (DW-219), więc epika poprawia też tę kolejność. Do budowy obowiązują W1–W10.

## Outcome

Pilotem da się dojść do każdej kontrolki odtwarzacza Netflixa i jej panelu, a nakładka przerywająca ma pierwszeństwo przed przyciskiem pominięcia; sygnałem jest success CAP-8 na `watch`.

## Done when

Do ustalenia w inception, po pomiarze na żywym odtwarzaczu (niezaufany klik kontrolek i pozycji paneli, suwak głośności i oś czasu bez klawiatury, chowanie paska), poprawce AD-6 i AD-7 przez architekturę (nowy zaufany klawisz tylko przez AD-1) i refinemencie UX.

## Boundaries

Gałąź `watch` drivera Netflixa (`web/page/drivers/netflix`), pasek kontrolek i panele kontrolek, łańcuch pierwszeństwa nakładki, panelu, paska i przycisku pominięcia. Nie: klawiatura ekranowa (epic-osk), karty do oceny (epic-do-oceny), hotfix drivera i jego ścieżka (epic-deploy-resilience).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-8
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1, AD-6 („Panel dźwięku i napisów na `watch`”, pierwszeństwo), AD-7, AD-13 („Hotfix drivera”)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → „Odtwarzacz Netflixa (`watch`)”, W1–W10, J5, „Kierunek docelowy: pasek kontrolek odtwarzacza”
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-198, DW-219, DW-134

## Notes

- Decision (2026-11-11 (auto), Sofia, replan epic-osk po epice 12): epika powstaje z DW-198 i DW-219 według rekomendacji UX (`8992f66`): osobna epika odtwarzacza po epikach MVP, które jeszcze czekają, a nie `epic-osk`, bo nie dotyczy klawiatury, a przepisuje gałąź `watch` drivera. Szkielet bez cięcia na wpisy; inception ma pomiar, architekturę i refinement UX.
- Decision (2026-11-11 (auto), Sofia): DW-219 może pójść wcześniej jako hotfix drivera (AD-13, „Hotfix drivera”: bez zmiany kontraktów), jeśli obserwacja DW-134 w odbiorze epic-do-oceny pokaże nakładkę i przycisk pominięcia naraz; wtedy sesja, która prowadzi tablicę, robi z niego wpis w backlogu i wyjmuje go z tej epiki.
- Deferred (2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), zamknięcie epic-osk): przy inception tej epiki (pomiar na żywym odtwarzaczu) wziąć obserwacje przeniesione z epic-osk, bo epika zmienia `web/page` i uruchamia kontrole D-pada i pauzy jako bramki: DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156 (wrócił w E2E 8.21 #3: `watch-keys-paused-left` 10,04 s przy limicie 10 s), DW-165, DW-180, DW-186, DW-211, DW-213, DW-214, DW-229, DW-230, DW-255; żywe pomiary na koncie: DW-86 (prawdziwy `limit`), DW-87 (inny profil, tylko za zgodą użytkownika), DW-88 (profil z PIN-em); DW-299 (klawiatura bez pola na `search`, wpis dopiero po zgodzie użytkownika na przebieg `tools/check-netflix-pause.ps1`). Wpisy zostają `open` jako obserwacje; wpis rejestru dostaje Update przy każdym przebiegu bramki.
