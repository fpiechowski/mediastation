---
title: "Kropka na zakładce jest zbyt ściśnięta poziomo"
type: bugfix
ticket: 12
created: '2026-11-29'
status: built
baseline_revision: '480279e727518b3c028d4f6ce6ffa7a5880f1202'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `web/shell/src/tokens.css` -- tokeny `--tab-padding-left: 32px` i `--tab-padding-right: 68px` w miejsce `--tab-padding-x`; `.tab` padding `0 var(--tab-padding-right) 0 var(--tab-padding-left)`; `.tab-running-dot` `right: 28px` -- geometria z DESIGN.md (opcja (a) Sally).
- [x] `web/shell/src/tokens.test.ts` -- test paddingu czyta cztery wartości `components.tab.padding`: `--tab-padding-right` = prawa, `--tab-padding-left` = lewa, góra i dół = `0` -- test jest teraz czerwony i ma śledzić nowy token.
- [x] `web/shell/src/tabRunningDot.test.ts` (nowy) -- test geometrii z reguł `tokens.css` (`?raw`, wzorzec `rule()` z `Tile.test.tsx`, wartości `var(--…)` rozwiązane z `:root`): z `.tab` padding-right P, z `.tab-running-dot` `right` R, `width` W, rozłożenie halo S z `box-shadow`. Sprawdza: R − S ≥ 24 (halo do prawej krawędzi pigułki); P − (R + W + S) ≥ 24 (halo do końca napisu, bo napis kończy się na padding-right, a kropka jest poza przepływem); `position: absolute`, `top: 50%`, `transform: translateY(-50%)`, `height` = W = 12px, `.tab` `height` 64px i `position: relative`; `.tab--active` i `.tab--focused` nie ustawiają `padding`, `right`, `top`, `transform`, `width`, `height` ani `box-shadow`, więc trzy stany mają tę samą geometrię; `right` kropki = `components.tab-running-dot.right` z DESIGN.md -- kryterium 3 biletu.

**Acceptance Criteria:**
- Given zakładka z kropką w stanie nieaktywnym, aktywnym albo z fokusem, when `npm test` czyta reguły `tokens.css`, then halo ma 24 px do prawej krawędzi pigułki i 24 px do końca napisu (≥ 24 px w obu miejscach).
- Given kropka pojawia się albo znika, when `npm test` sprawdza reguły, then padding pigułki jest ten sam z kropką i bez niej, kropka jest poza przepływem, a jej środek leży na połowie wysokości 64 px (`top: 50%`, `translateY(-50%)`).
- Given DESIGN.md z paddingiem `0 68px 0 32px` i `right: 28px`, when `npm test` uruchamia `tokens.test.ts`, then wszystkie testy tokenów przechodzą, a istniejące testy kropki w `Placeholder.test.tsx` przechodzą bez zmian.

## Implementation Notes

- Plan wdrożony bez odchyleń, w sesji Dev 14.12 (`bmad-build-auto 14.12 full`), ran on UM760 (F7BSI, EliteMini Series). Baza `047e3a1ef8c78640013e694455b6f29977c97503` jest przodkiem HEAD.
- `tokens.css`: `--tab-padding-x` zastąpiony przez `--tab-padding-left: 32px` i `--tab-padding-right: 68px`; `.tab` ma `padding: 0 var(--tab-padding-right) 0 var(--tab-padding-left)`; `.tab-running-dot` ma `right: 28px`. Komentarz nad regułą kropki jest po angielsku (polityka języków) i odsyła do testu po liczby.
- `tokens.test.ts`: test paddingu dzieli `components.tab.padding` na `top right bottom left` i porównuje prawą i lewą wartość z tokenami; góra i dół muszą być `0`.
- `tabRunningDot.test.ts` (nowy): wzorzec `rule()` z `Tile.test.tsx`, własny `declaration()` rozwiązuje `var(--…)` z `:root`. Siedem testów. Sprawdzone przez mutację: przy `right: 14px` czerwone są test odstępu do krawędzi pigułki i test zgodności z DESIGN.md.
- Pułapka: w teście `RegExp` budowany z szablonu wymaga podwójnych ukośników (`\\s`, `\\n`); pojedynczy ukośnik cicho psuje wzorzec.
- `--tab-padding-x` nie występuje już w `web/` (grep). Bez zmian w DESIGN.md, C#, `Placeholder.tsx`. CRLF zachowane w `tokens.css`, `tokens.test.ts` i nowym pliku.
- Commit kodu: `0db2890461a9815c74446d24f04fe94d65650099`.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 18 findings — high 0, medium 0, low 13, false 5, maybe-false 0 (routes: 3 patch, 15 reject; no intent_gap, bad_plan or defer)
- findings:
  - Blind Hunter
    - `[false]` `[reject]` DESIGN.md nie jest w diffie — DESIGN.md zmienił commit 4407fc13, a `tokens.test.ts` czyta go i przechodzi (2407 testów zielonych na `0db28904`).
    - `[false]` `[reject]` `--tab-padding-x` może być użyty gdzie indziej — grep w `web/` (`*.ts`, `*.tsx`, `*.css`) nie znajduje użycia; recenzent weryfikacji potwierdził to samo.
    - `[low]` `[reject]` Etykieta nie jest wyśrodkowana bez kropki, rząd szerszy o 108 px — to wymóg planu i DESIGN.md (Sally, opcja (a), padding-right 68 px na każdej zakładce); intencja wyklucza wariant z klasą modyfikującą, bo szerokość nie może skakać.
    - `[low]` `[reject]` Test stanów sprawdza tylko dwa selektory — dziś w `tokens.css` nie ma innych reguł `.tab…`/`.tab-running-dot` (grep), więc zła wartość nie istnieje; strażnik dla hipotetycznej reguły wymagałby skanu wszystkich selektorów.
    - `[low]` `[patch]` Nazwa testu „pill is as wide with the dot as without it” obiecuje więcej, niż sprawdza — poprawka: nowa nazwa mówi o wyjęciu z przepływu i paddingu na `.tab`, a test sprawdza też brak `margin` na kropce.
    - `[low]` `[reject]` Kruche parsowanie tekstu (regex halo, liczby 64 i 12 w teście, regex bloku DESIGN.md na końcu `components`, brak asercji `border`) — `components.tab-running-dot` nie jest ostatnim kluczem, `.tab` nie ma obramowania, a liczby 64 i 12 wymaga plan; naprawa dodałaby gałęzie bez zysku.
    - `[low]` `[patch]` Komentarz CSS po polsku i z powtórzoną arytmetyką; `MIN_GAP` bez źródła — poprawka: komentarz po angielsku bez liczb (liczby trzyma test), `MIN_GAP` ma komentarz ze źródłem (skala spacing 24 px DESIGN.md, ticket 14.12).
    - `[false]` `[reject]` Brak testu `z-index`, `pointer-events` i kontrastu — kropka ma `aria-hidden`, nie jest interaktywna i nie ma `z-index`; ticket tego nie wymaga.
  - Edge Case Hunter
    - `[low]` `[reject]` Reguła stanu z aliasem (`padding-right`, `margin`, `inset`, `border`) przeszłaby test — żadna taka reguła nie istnieje; ta sama przyczyna co wiersz „test stanów sprawdza tylko dwa selektory”.
    - `[low]` `[reject]` Reguła złożona `.tab--focused .tab-running-dot` nie jest sprawdzana — jej nie ma (grep), ta sama przyczyna.
    - `[low]` `[reject]` `rule()` czyta tylko pierwszy blok selektora; późniejszy duplikat albo `@media` nie jest widoczny — plik ma po jednym bloku każdego z tych selektorów, a zmiana wymagałaby parsera CSS.
    - `[low]` `[patch]` Test „as wide with the dot” słaby (`paddingRight > 0`, `position`) — to samo co wiersz o nazwie testu; dodany `margin` jest brakiem.
    - `[low]` `[reject]` Błąd parsowania na poziomie modułu psuje cały plik bez nazwanego testu — błąd rzuca jasny komunikat z nazwą właściwości, a plik jest w całości testem geometrii.
    - `[false]` `[reject]` Etykieta poza środkiem bez kropki, brak sprawdzenia nakładania z elementami po prawej — Sally sprawdziła miejsce (rząd kończy się ok. 730 px, `update-status` zaczyna się ok. 990 px nad rzędem), a to decyzja projektu.
  - Verification Gap Reviewer
    - brak znalezisk (0 wierszy).
  - Intent Alignment Auditor (opis, bez znalezisk do poprawy)
    - `[low]` `[reject]` Intencja żyje na powierzchni renderowanej, test liczy z tekstu CSS — shell testuje się bez DOM (AD-13), a kontrole na żywo są wyłączone; widok na TV idzie do odbioru użytkownika na UM760.
    - `[low]` `[reject]` Test nie liczy odstępów osobno dla trzech stanów, tylko pilnuje, że reguły stanów nie zmieniają geometrii — to ten sam dowód bez DOM: jedna geometria dla trzech stanów.
    - `[false]` `[reject]` Kryterium 4 („nie trzeba zmiany”) — nie ma zastosowania, odstępy to 2 px i 10 px przed zmianą.
    - `[low]` `[reject]` Test porównuje `right` z DESIGN.md, który ten sam ticket zmienił — DESIGN.md jest źródłem prawdy (DW-117), test ma właśnie pilnować zgodności.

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

**Wynik (2026-11-29, ran on UM760; wszystkie polecenia po poprawkach przeglądu, na commicie `0db2890461a9815c74446d24f04fe94d65650099`, drzewo czyste poza planem):**
- `cd web && npm ci` -- exit 0 (commit `0db2890461a9815c74446d24f04fe94d65650099`)
- `cd web && npm run contracts` -- exit 0 (commit `0db2890461a9815c74446d24f04fe94d65650099`)
- `cd web && npm run typecheck` -- exit 0 (commit `0db2890461a9815c74446d24f04fe94d65650099`)
- `cd web && npm test` -- exit 0, 60 plików, 2407 testów zielonych, w tym `tokens.test.ts` i `tabRunningDot.test.ts` (7 testów); czerwonych testów brak (commit `0db2890461a9815c74446d24f04fe94d65650099`)
- Przed poprawkami przeglądu to samo na commicie `480279e727518b3c028d4f6ce6ffa7a5880f1202` plus zmiany w drzewie: `typecheck` exit 0, `npm test` exit 0, 2407 testów. Mutacja `right: 14px` w `tokens.css`: `tabRunningDot.test.ts` 2 czerwone (odstęp halo do krawędzi pigułki; zgodność z DESIGN.md), po przywróceniu zielone.
- Logi: poza repozytorium, w folderze tymczasowym `14.12-logs` (`npm-ci.log`, `npm-ci2.log`, `contracts.log`, `typecheck.log`, `test.log`).
- Bez `dotnet test` (brak zmian w C#).
- Punkt na żywo (ekran główny z kropką): not-applicable, live checks off.

**Live (not-applicable: live checks off):**
- Ekran główny na UM760 z aplikacją w tle na Video: halo kropki z widocznym odstępem 24 px od napisu i od prawej krawędzi pigułki, w stanie nieaktywnym, aktywnym i z fokusem; rząd zakładek nie skacze, gdy kropka się pojawia — not-applicable, live checks off; idzie do odbioru użytkownika na UM760.

## Auto Run Result

Status: built (etap dev, `bmad-build-auto 14.12 full`, ran on UM760 (F7BSI, EliteMini Series), baza 047e3a1ef8c78640013e694455b6f29977c97503 jest przodkiem, kod na commicie `0db2890461a9815c74446d24f04fe94d65650099`).

- Zmiana: padding każdej zakładki `0 68px 0 32px` (tokeny `--tab-padding-left`, `--tab-padding-right`) i kropka `right: 28px`; halo ma 24 px do prawej krawędzi pigułki i 24 px do końca napisu, pionowe wyśrodkowanie bez zmian.
- Pliki: `web/shell/src/tokens.css` (tokeny, padding `.tab`, `right` kropki, komentarz), `web/shell/src/tokens.test.ts` (test czterech wartości paddingu), `web/shell/src/tabRunningDot.test.ts` (nowy, 7 testów geometrii halo, stanów i zgodności z DESIGN.md).
- Przegląd (thorough, cztery soczewki): 18 znalezisk, high 0, medium 0, low 13, false 5. Poprawki (3, wszystkie `low`): nazwa i zakres jednego testu, komentarz CSS po angielsku, źródło `MIN_GAP`. Odroczone: 0. Odrzucone: 15, każde z powodem w `## Review Triage Log`.
- `followup_review_recommended: false` (żaden `high`, żaden `medium` nie został poprawiony; poprawione: 0 high, 0 medium, 3 low).
- Weryfikacja: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` exit 0; 2407 testów zielonych; szczegóły w `## Verification`. Punkt na żywo: not-applicable, live checks off.
- Ryzyka: każda pigułka jest szersza o 36 px (rząd ok. 108 px), etykieta leży bliżej lewej krawędzi, bo padding-right 68 px jest zawsze; to decyzja Sally w DESIGN.md. Wygląd na ekranie TV idzie do odbioru użytkownika na UM760.

## Auto Run Result (plan stage, attempt 2)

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
