---
title: "Kropka na zakładce jest zbyt ściśnięta poziomo"
ticket: 12
status: blocked
blocked_at: "2026-11-29"
blocked_reason: "design token change needed: 24px gaps need components.tab-running-dot.right >= 28px (DESIGN.md 14px) and tab padding-right >= 68px (DESIGN.md components.tab.padding 0 32px, pinned by tokens.test.ts); DESIGN.md change is a Sally session"
---

## Auto Run Result

Status: blocked (etap planu, `bmad-build-auto 14.12 full`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), baza 047e3a1ef8c78640013e694455b6f29977c97503).

Blocking condition: poprawka wymaga zmiany tokenów DESIGN.md, a brief zabrania zmiany DESIGN.md w tym wpisie.

Dowód z kodu i DESIGN.md:
- `web/shell/src/tokens.css:289-323`: `.tab` ma `padding: 0 var(--tab-padding-x)` (32px). `.tab-running-dot` ma `right: 14px`, kropkę 12px i halo `0 0 0 4px`.
- DESIGN.md frontmatter: `components.tab.padding: 0 32px`, `components.tab-running-dot.right: 14px`, a `note` mówi, że kropka z halo zajmuje 10–30px od prawej krawędzi w padding-right 32px. `web/shell/src/tokens.test.ts:139-141` wymaga, żeby `--tab-padding-x` był równy poziomemu paddingowi `components.tab`.
- Teraz: halo ma 10px do prawej krawędzi pigułki i 2px do końca napisu.
- Geometria dla kryterium 1: halo ma 20px szerokości (12 + 2 × 4). Odstęp do prawej krawędzi = `right` − 4 ≥ 24, więc `right` ≥ 28px. Odstęp do napisu = padding-right − (`right` + 16) ≥ 24, więc padding-right ≥ 68px.
- Kropka jest poza przepływem, a szerokość pigułki nie może się zmienić, gdy kropka się pojawia (kryterium 2, Boundaries). Dlatego każda zakładka musi zawsze mieć padding-right ≥ 68px. To zmienia `components.tab.padding` (albo dodaje nowy token) i `components.tab-running-dot.right`.
- Kryterium 4 („nie trzeba zmiany”) nie ma zastosowania: odstępy 10px i 2px są mniejsze niż 24px.

Pytanie do decyzji (DESIGN.md, sesja Sally): jaka jest nowa geometria zakładki? Opcje: (a) asymetryczny padding `0 68px 0 32px` dla każdej zakładki i `right: 28px` (rząd zakładek szerszy o 108px); (b) symetryczny padding 68px (rząd szerszy o 216px); (c) inna. Po zmianie DESIGN.md wpis wraca do planu: zmiana `tokens.css`, `tokens.test.ts` i test Vitest geometrii kropki.

Testy i buildy: nie uruchomione, bo etap planu zatrzymał się przed kodem. Kontrole na żywo: not-applicable, live checks off.

## UX Decision

Decision (2026-11-29 (auto), Sally, sesja „Sally 14.12: geometria zakładki z kropką”, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): opcja (a). DESIGN.md ma teraz:
- `components.tab.padding`: `0 32px` → `0 68px 0 32px`, dla każdej zakładki, także bez kropki. Szerokość pigułki nie zmienia się, gdy kropka się pojawia albo znika.
- `components.tab-running-dot.right`: `14px` → `28px`. `note` tego tokenu i wiersz Components → Tab opisują nową geometrię.
- `components.update-status.note`: koniec rzędu zakładek „ok. 620px” → „ok. 730px”.

Geometria: halo ma 20px (12 + 2 × 4). Halo zajmuje 24–44px od prawej krawędzi pigułki. Odstęp halo do prawej krawędzi = 28 − 4 = 24px. Odstęp halo do końca napisu = 68 − 44 = 24px. Środek kropki zostaje na 32px wysokości 64px (top 50%, translateY(-50%)).

Mieszczenie na 1920×1080: rząd ma 3 zakładki (Video, Audio, Game; `web/shell/src/focus.ts` `CATEGORIES`, EXPERIENCE.md → Home). Każda pigułka rośnie o 36px, więc rząd rośnie o ok. 108px: koniec ok. 730px od lewej, przy granicy 1808px (1920 − gutter 112px). Linia `update-status` leży nad rzędem (dół ok. 150px, rząd od 172px) i zaczyna się ok. 990px od lewej, więc nic nie nachodzi. Opcja (b) (symetryczne 68px) daje za szerokie pigułki bez zysku; odrzucona. Asymetryczny padding ma precedens w DESIGN.md (`padding: 0 18px 0 14px`).

Dla dev (kod nie jest częścią tej sesji):
- `web/shell/src/tokens.css:79` `--tab-padding-x: 32px` i `:292` `padding: 0 var(--tab-padding-x)`: zmień na padding `0 68px 0 32px` (np. tokeny `--tab-padding-left: 32px` i `--tab-padding-right: 68px`).
- `web/shell/src/tokens.css:315` `right: 14px` → `right: 28px`.
- `web/shell/src/tokens.test.ts:139-141`: test bierze drugi element `components.tab.padding` (teraz `68px`) jako `--tab-padding-x`; dopasuj test do czterech wartości paddingu.
- Test Vitest geometrii kropki z kryterium 3 biletu.
