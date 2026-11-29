---
title: "Kropka na zakładce jest zbyt ściśnięta poziomo"
type: bugfix
ticket: 12
created: '2026-11-29'
status: ready-for-dev
baseline_revision: ''
route: full
route_source: pinned
risk: low
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Halo kropki „w tle” na zakładce ma ok. 2 px do końca napisu i 10 px do prawej krawędzi pigułki (`.tab` padding 32 px, kropka `right: 14px`). Bilet wymaga co najmniej 24 px po obu stronach.

**Approach:** Wdrożyć geometrię, którą Sally zapisała w DESIGN.md (commit 4407fc13, sekcja `## UX Decision` niżej): padding każdej zakładki `0 68px 0 32px` i kropka `right: 28px`. Test tokenów czyta cztery wartości paddingu, a nowy test Vitest sprawdza odstępy halo i pionowe wyśrodkowanie z reguł `tokens.css`.

## Boundaries & Constraints

**Always:** Każda zakładka ma padding-right 68 px, także bez kropki, więc szerokość pigułki nie zmienia się, gdy kropka się pojawia albo znika. Kropka zostaje `position: absolute`, 12 px, halo `0 0 0 4px`, `top: 50%` i `translateY(-50%)`. Pigułka zostaje 64 px. `.tab--active` i `.tab--focused` nie zmieniają paddingu ani położenia kropki. `tokens.css` ma wartości z frontmattera DESIGN.md. CRLF zostaje w `tokens.css` i `tokens.test.ts`.

**Never:** Bez zmian w DESIGN.md (już zmieniony), w C#, w `Placeholder.tsx` i w logice kropki (`tabsWithBackground`). Bez nowych zależności npm i bez środowiska jsdom dla testów shella (AD-13: shell bez DOM). Bez uruchamiania aplikacji, Edge i `tools/check-*` na żywo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Odstęp do krawędzi | `.tab-running-dot` `right` 28 px, halo 4 px | prawa krawędź halo 24 px od prawej krawędzi pigułki | test czerwony przy < 24 px |
| Odstęp do napisu | padding-right 68 px, kropka 12 px | lewa krawędź halo (28 + 12 + 4 = 44 px od prawej) 24 px od końca napisu (68 px od prawej) | test czerwony przy < 24 px |
| Stany zakładki | `.tab`, `.tab--active`, `.tab--focused` | reguły stanów nie mają `padding`, `right`, `width`, `height`, `top`, `transform` ani `box-shadow`, więc geometria jest ta sama | test czerwony, gdy reguła stanu ustawi któryś z nich |
| Zakładka bez kropki | aplikacja `NotRunning` | padding-right nadal 68 px (padding na `.tab`, nie na stanie z kropką) | — |

</intent-contract>

## Code Map

- `web/shell/src/tokens.css:75-80` -- `:root`, blok `components.tab`: `--tab-padding-x: 32px` (linia 79). Zastąpić tokenami `--tab-padding-left: 32px` i `--tab-padding-right: 68px`; `--tab-padding-x` usunąć (jedyne użycie: linia 292).
- `web/shell/src/tokens.css:289-299` -- `.tab`: `padding: 0 var(--tab-padding-x)` (linia 292) → `padding: 0 var(--tab-padding-right) 0 var(--tab-padding-left)`. `position: relative`, `display: flex`, `align-items: center`, `height: var(--tab-height)` zostają.
- `web/shell/src/tokens.css:301-309` -- `.tab--active`, `.tab--focused`: tylko `background` i `color`; bez zmian.
- `web/shell/src/tokens.css:311-323` -- `.tab-running-dot`: `right: 14px` (linia 315) → `right: 28px`. Komentarz nad regułą może podać odstępy 24 px. Reszta reguły bez zmian.
- `web/shell/src/tokens.test.ts:139-142` -- test `--tab-padding-x is the horizontal padding of components.tab` bierze drugą wartość paddingu; po 4407fc13 jest czerwony (68px ≠ 32px). Zastąpić testem, który dzieli `components.tab.padding` na cztery wartości (`top right bottom left`) i porównuje `--tab-padding-right` z prawą, a `--tab-padding-left` z lewą. Funkcje `token()` i `property()` w tym pliku do użycia.
- `web/shell/src/Tile.test.tsx:21-25` -- wzorzec `rule(selector)`: czyta blok reguły z `tokens.css?raw` (CSS jest włączony w `web/vitest.config.ts`, `css.include: [/tokens\.css/]`). Nowy test użyje tego samego sposobu.
- `web/shell/src/Placeholder.tsx:52` -- `<span className="tab-running-dot" aria-hidden="true" />` w `<li class="tab ...">`; tylko do odczytu.
- `web/shell/src/Placeholder.test.tsx:18-53` -- testy stanów kropki (tylko Background); muszą dalej przechodzić, bez zmian.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md:173-193` -- `components.tab.padding: 0 68px 0 32px`, `components.tab-running-dot.right: 28px`, `size: 12px`, `halo: '0 0 0 4px …'`; tylko do odczytu.
- Sprawdzone 2026-11-29 na UM760: nic innego nie zależy od paddingu zakładki. `--tab-padding-x` występuje tylko w `tokens.css:79,292` i `tokens.test.ts:139-141`; `layout.ts` i `web/page` go nie używają; nie ma snapshotów; C# nie zna paddingu. Testu pionowego wyśrodkowania dotąd nie było (plan `plan-dw-tab-running-dot-centred.md`: „No test pins the position”), więc nowy test go dodaje.

## Tasks & Acceptance

**Execution:**
- [ ] `web/shell/src/tokens.css` -- tokeny `--tab-padding-left: 32px` i `--tab-padding-right: 68px` w miejsce `--tab-padding-x`; `.tab` padding `0 var(--tab-padding-right) 0 var(--tab-padding-left)`; `.tab-running-dot` `right: 28px` -- geometria z DESIGN.md (opcja (a) Sally).
- [ ] `web/shell/src/tokens.test.ts` -- test paddingu czyta cztery wartości `components.tab.padding`: `--tab-padding-right` = prawa, `--tab-padding-left` = lewa, góra i dół = `0` -- test jest teraz czerwony i ma śledzić nowy token.
- [ ] `web/shell/src/tabRunningDot.test.ts` (nowy) -- test geometrii z reguł `tokens.css` (`?raw`, wzorzec `rule()` z `Tile.test.tsx`, wartości `var(--…)` rozwiązane z `:root`): z `.tab` padding-right P, z `.tab-running-dot` `right` R, `width` W, rozłożenie halo S z `box-shadow`. Sprawdza: R − S ≥ 24 (halo do prawej krawędzi pigułki); P − (R + W + S) ≥ 24 (halo do końca napisu, bo napis kończy się na padding-right, a kropka jest poza przepływem); `position: absolute`, `top: 50%`, `transform: translateY(-50%)`, `height` = W = 12px, `.tab` `height` 64px i `position: relative`; `.tab--active` i `.tab--focused` nie ustawiają `padding`, `right`, `top`, `transform`, `width`, `height` ani `box-shadow`, więc trzy stany mają tę samą geometrię; `right` kropki = `components.tab-running-dot.right` z DESIGN.md -- kryterium 3 biletu.

**Acceptance Criteria:**
- Given zakładka z kropką w stanie nieaktywnym, aktywnym albo z fokusem, when `npm test` czyta reguły `tokens.css`, then halo ma 24 px do prawej krawędzi pigułki i 24 px do końca napisu (≥ 24 px w obu miejscach).
- Given kropka pojawia się albo znika, when `npm test` sprawdza reguły, then padding pigułki jest ten sam z kropką i bez niej, kropka jest poza przepływem, a jej środek leży na połowie wysokości 64 px (`top: 50%`, `translateY(-50%)`).
- Given DESIGN.md z paddingiem `0 68px 0 32px` i `right: 28px`, when `npm test` uruchamia `tokens.test.ts`, then wszystkie testy tokenów przechodzą, a istniejące testy kropki w `Placeholder.test.tsx` przechodzą bez zmian.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Kryterium 4 biletu („nie trzeba zmiany”) nie ma zastosowania: dziś odstępy to 2 px i 10 px. Zakaz zmiany DESIGN.md z pierwszego briefu już nie obowiązuje, bo Sally zmieniła DESIGN.md w 4407fc13; ten plan tylko wdraża te tokeny.

Shell testuje się bez DOM (`environment: 'node'`, AD-13), więc test geometrii liczy z reguł CSS, a nie z `getBoundingClientRect`. Widok na ekranie TV idzie do odbioru użytkownika na UM760.

Decision (2026-11-29 (auto), Plan 14.12 #2): status planu `blocked` → `draft` → `ready-for-dev` na polecenie Ticket leada (brief `14.12-plan-2.md`), bo przyczyna blokady (zmiana DESIGN.md) jest usunięta. Dwa tokeny `--tab-padding-left` i `--tab-padding-right` zamiast `--tab-padding-x`, bo padding nie jest już symetryczny.

## Verification

**Commands:**
- `cd web && npm ci` -- expected: exit 0 (świeży worktree)
- `cd web && npm run contracts` -- expected: exit 0 (typy generowane przed typecheck)
- `cd web && npm run typecheck` -- expected: exit 0
- `cd web && npm test` -- expected: exit 0, wszystkie pliki zielone, w tym `tokens.test.ts` i nowy `tabRunningDot.test.ts`

Zapisz w planie każde polecenie, jego kod wyjścia i commit, na którym biegło. Bez `dotnet test`: zmiana nie dotyka C# (`npm run contracts` uruchamia tylko eksport schematu).

**Live (not-applicable: live checks off):**
- Ekran główny na UM760 z aplikacją w tle na Video: halo kropki z widocznym odstępem 24 px od napisu i od prawej krawędzi pigułki, w stanie nieaktywnym, aktywnym i z fokusem; rząd zakładek nie skacze, gdy kropka się pojawia — not-applicable, live checks off; idzie do odbioru użytkownika na UM760.

## Auto Run Result

Status: ready-for-dev (etap planu, próba 2, `bmad-build-auto 14.12 full. Halt after planning.`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), HEAD 4407fc131f1e2887824a92597ba206c031b1db70, baza 047e3a1ef8c78640013e694455b6f29977c97503 jest przodkiem).

- Plan wdraża tokeny DESIGN.md z 4407fc13: `tokens.css` (padding zakładki `0 68px 0 32px`, kropka `right: 28px`), `tokens.test.ts` (cztery wartości paddingu) i nowy `tabRunningDot.test.ts` (geometria halo i pionowe wyśrodkowanie).
- Nic innego nie zależy od starego paddingu (bez snapshotów, bez obliczeń szerokości, bez C#).
- Warning `oversized`: plan z historią próby 1 i decyzją UX ma ok. 1660 słów.
- Testy i buildy: nie uruchomione, etap planu. Kontrole na żywo: not-applicable, live checks off.

## Auto Run Result (attempt 1, 2026-11-29)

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
