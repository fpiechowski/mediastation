---
title: 'L3 Netflix: tytuł, okno modalne i ekran odtwarzania (title, modal, watch-audio-subtitle)'
type: feature
ticket: '10'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'b1259439aa3fa9c2ace91ff57785c879644213e1'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Ekrany `modal`, `title` i `watch` (panel audio i napisów) drivera Netflixa nie mają przypadku L3 w prawdziwym Edge. Pozycje mapy `check-netflix-screens#3`, `#4`, część `modal` pozycji `#6` i `check-netflix-dpad#7` mają status `gap` z właścicielem tej epiki (Done when 2 i 6, R9).

**Approach:** Nowy plik `web/page/edge/netflix-detail.edge.test.ts` z przypadkami nazwy ekranu, ringu, kierunku i Back dla `modal.html`, `title.html` i `watch-audio-subtitle.html`, plus trzy przypadki „w jednym dokumencie” (OK na karcie → modal → powrót na kartę; OK na `play-button` → `watch` → Back → modal; `history.back` zamyka modal). Kroki z `page-steps.ts` (4.9). `layout.css` dostaje dwie reguły dla okna modalnego. Przypadek ujemny (verify 2) to piąty test w `tools/l3-mutation.test.mjs`.

## Boundaries & Constraints

**Always:**
- Każdy przypadek z Edge powstaje przez `fixtureSuite`/`fixtureCase` z listą plików, na których stoi. Jeden start Edge na przypadek (`launchEdge` w przypadku, `close` w `afterEach`, jak w `netflix-browsing.edge.test.ts`). Każdy przypadek kończy `expect(run.errors).toEqual([])`.
- Asercje tylko na zachowanie (AD-19): nazwa i `root` ekranu (równa wpisowi `screens.json`), selektor drivera, na którym stoi ring, ring w oknie (`ringInWindow`, `scrollX === 0`), położenie względem poprzedniego (indeks w kolejności DOM, `left`), `id` elementu z ringiem, `target` z `actionResult`, `handled` z `backResult`, liczba klików na celu. Bez `aria-label`, `href`, tytułów, nazw ścieżek audio i napisów i stałych liczb elementów: pętle mają górną granicę z DOM.
- Wait na zdarzenie albo stan z limitem, nigdy stały czas jako warunek (DW-463): `waitMessage`, `settle`, `act`, `back`.
- Bodźce w stronie (słuchacz kliku z `preventDefault`, zastępnik zamknięcia, `pushState`/`popstate`, podmiana `body`) idą przez `run.cdp.evaluate` przed akcją, jak w 4.9. Zastępnik robi tylko to, co robi Netflix (usuwa modal, panel, zmienia adres i `body`); driver działa bez zmian.
- Adresy: `title.html` pod `/title/<id>`, `watch-audio-subtitle.html` pod `/watch/<id>` (`new URL(path, startUrl())`), `modal.html` i `browse.html` pod `startUrl`.
- `layout.css`: tylko rozmiar i miejsce (strażnik `fixture-guard.test.ts`: bez `url(`, `@import`, `//`, `display: none`, słowa `visibility`).
- Pliki `.ts` i `.mjs` jak w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku.

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `web/page/edge/harness.ts`, `fixture-cases.ts`, `netflix.edge.test.ts`, `netflix-browsing.edge.test.ts`, `web/vitest.edge.config.ts`, `web/package.json`, plików C# w `tests/`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `ci.yml`.
- Zmiana drivera (`web/page/drivers/netflix/*.ts`), runtime (`web/page/runtime/`), plików HTML fixture'ów i `screens.json`.
- Zmiana `tools/coverage-map.json` (tylko ticket 14), architektury, starych wpisów DW. Wpis DW-410.
- Prawdziwa nawigacja (`/browse?jbv=…`, `/watch/<id>` z sieci): `Fetch` ją blokuje. Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `modal.html`, start | `startUrl`, bez klawisza | `screen {modal, root:false}`; ring na `play-button` w modalu, w oknie | — |
| `modal.html`, ruch | `right` do `none`, `left`, `down` do `none`, `up` do akcji | `right`: następna akcja (`left` większy); krawędź `none`, ten sam `id`; `left` wraca o jeden; `down`: treść modalu, potem indeks +1; `up` wraca, z pierwszej treści na akcję; każdy ring w modalu | — |
| `modal.html`, Back | zastępnik: klik zamknięcia usuwa modal | `backResult {handled:true}`; 1 klik zamknięcia; brak ringu; potem `screen {browse, root:true}`, jeden `hello` | — |
| `modal.html`, `history.back` | `pushState`, słuchacz `popstate` usuwa modal, `history.back()` | `screen {browse, root:true}` w tym samym dokumencie | — |
| modal → watch → modal | `modal.html` + `body` z `watch-audio-subtitle.html` bez panelu; `ok` na `play-button`; Back | `actionResult {modalAction}`, 1 klik `play-button`; `screen {watch, root:false}`; Back `{handled:true}` (driver woła `history.back`); `screen {modal}`, ring na `play-button` | — |
| browse → modal → karta | `browse.html`; zastępnik: klik karty (`preventDefault`) dokleja modal z `modal.html`; `right`, `ok`, strzałki, Back | `ok` → `card`, brak ringu; `screen {modal}`, ring na `play-button`; każda strzałka: ring w modalu; Back: 1 klik zamknięcia, `screen {browse}`, ring na tej samej karcie (ten sam `id`) bez klawisza | — |
| `title.html` | `/title/<id>`; ruch jak w modalu; Back z zastępnikiem (usuwa modal, `replaceState` na `/browse`) | `screen {title, root:false}`; ring na `play-button`; Back `{handled:true}`, 1 klik zamknięcia, brak ringu, potem `screen {browse, root:true}` | — |
| `watch-audio-subtitle.html`, start | `/watch/<id>`, panel otwarty w zrzucie | `screen {watch, root:false}`; ring na `[data-uia^="subtitle-item-selected"]` w panelu, w oknie | — |
| `watch-audio-subtitle.html`, ruch | `down`, `up` do `none`, `right`, `left` | `down`: indeks +1 w kolumnie (`ul`); `up` do indeksu 0, potem `none`; `right` z kolumny napisów: `none`; `left`: ring na `[data-uia^="audio-item-selected"]` | — |
| `watch-audio-subtitle.html`, Back | zastępnik: `mouseleave` na panelu usuwa panel; Back, `right`, `left`, Back, `up` | Back 1 `{handled:true}`, zdarzenia wyjścia na panelu z `isTrusted: false` (≥ 1), ring na `control-audio-subtitle`; `right`/`left` po przyciskach paska, powrót na ten sam `id`; Back 2 `{handled:true}`, brak ringu; `up` → `none` | — |
| Przypadek ujemny (verify 2) | kopia `modal.html` bez `<a data-uia="play-button" …></a>`, `MS_FIXTURE_DIR`, zestaw `modal.html` | dziecko Vitest kod ≠ 0; przypadek ringu `failed` z komunikatem o `play`; przypadek ekranu `passed`; `modal.html` `executed` > 0 | — |

</intent-contract>

## Code Map

- `web/page/edge/page-steps.ts` (4.9; do użycia, bez zmian) -- `ringState(run, probe)` z `RingProbe` (`selectors`, `row {container, item}`), `ringInWindow`, `act(run, key, probe)` (`result`, `target`, `ring`), `back(run)` (`handled`), `messagesOf`.
- `web/page/edge/netflix-browsing.edge.test.ts` (tylko do odczytu) -- wzór pliku: `afterEach` z `close` i `rmSync` `:57-65`, `listedScreen` `:68-73`, `startUrl` `:75-77`, `start` `:80-85`, `screenOf` `:88-90`, `expectRing` `:97-103`, `key` `:106-110`, `bodyOf` `:113-118`, `countOf` `:121-123`; podmiana `body` w jednym dokumencie `:198-228`; słuchacz kliku z `preventDefault` `:503-525`; przypadek bez Edge na końcu pliku (`screens.json` dla plików pliku).
- `web/page/edge/harness.ts` (tylko do odczytu) -- `launchEdge`, `EdgeRun.openFixture({driver, file, url})`, `waitMessage(pred, limitMs)`, `settle`, `messages`, `errors`, `cdp.evaluate`; `fixtureSource('netflix').dir`.
- `web/page/drivers/netflix/driver.ts` (tylko do odczytu) -- `MODAL` `:37`, `CLOSE` `:38`, `ACTIONS` `:39`, `CONTENT` `:40`, `CARD_ITEM` `:41`; `clickTarget` `:296-300` (`modalAction`, `modalContent`, `card`); `modalRows` `:308-317`; ekran `title` = `/title` + modal `:567`; OK na karcie: `clicked`, ring zdjęty `:663-667`; `onScreen` stawia ring w modalu `:733-737` i wraca na kartę `:740-743`; `onBack`: `watch` (panel → pasek → `history.back`) `:778-799`, modal i `title` klikają `CLOSE` `:811-815`.
- `web/page/drivers/netflix/watch-panel-controller.ts`, `watch-bar-controller.ts` (tylko do odczytu) -- panel otwarty dostaje ring na zaznaczeniu napisów; Back zamyka panel zdarzeniami wyjścia (`pointerout`, `pointerleave`, `mouseout`, `mouseleave`, bez zaufania) i stawia ring na przycisku panelu w pasku; Back na pasku chowa pasek.
- `web/page/drivers/netflix/fixtures/layout.css` -- dziś 12 reguł; brak reguły dla `a[data-uia="play-button"]` (szerokość 0, ring idzie na `add-to-my-list`, sonda 1) i dla `[data-uia="titleCard--container"]` (40 × 40 z reguły `[role="button"]`, treść w tej samej linii co akcje).
- `web/page/drivers/netflix/fixture-guard.test.ts:23-31` -- strażnik arkusza (tylko do odczytu).
- `web/page/drivers/netflix/{focus-modal,back,close,watch-panel,action-target,screens}.test.ts` -- L2 tych ekranów, źródło przypadków (Design Notes, „Wyprowadzenie z L2”).
- `tools/l3-mutation.test.mjs` -- `makeFolder(name, files, change, changed)` `:54`, `runTracer(name, dir, pattern, testFile)` `:65`, `assertion`, `counts`; wzór testu ujemnego 4.9 `:147-…`.
- `tools/l3-fixture-cases.mjs` (tylko do odczytu) -- `executed` na plik z raportu JSON.
- Bramka (tylko do odczytu): `npm-test-edge` biegnie wszystkie `*.edge.test.ts`; `selftests` biegnie `node --test tools/*.test.mjs`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/fixtures/layout.css` -- dodać `a[data-uia="play-button"] { display: inline-block; width: 120px; height: 40px; }` i `[data-uia="titleCard--container"] { display: block; width: 240px; height: 60px; }`; jedno zdanie w komentarzu nagłówka: akcje modalu w linii, treść modalu pod nimi, po jednej w linii. -- bez reguły przycisku ring w modalu nie staje na `play-button` (sonda 1).
- [ ] `web/page/edge/netflix-detail.edge.test.ts` -- nowy plik: przypadki z tabeli „Przypadki i pozycje mapy” (Design Notes), lokalne pomocniki w stylu 4.9 (`start(file, path?)`, `screenOf`, `expectRing`, `key`, `bodyOf`, sondy `RingProbe` modalu, karty i panelu), zastępniki z macierzy, przypadek bez Edge „screens.json gives each fixture of this file the screen that its cases expect”; komentarz nagłówka pliku jak w 4.9 (co sprawdza, czego nie). -- verify (1), (3).
- [ ] `tools/l3-mutation.test.mjs` -- piąty test „removing the play button of the modal gives a red ring case”: `makeFolder` z `['modal.html']` i zmianą `modal.html` (usuwa każdy `<a data-uia="play-button" …></a>`, asercja: usunięto ≥ 1), `runTracer` z `-t` tytułu zestawu `modal.html` na `page/edge/netflix-detail.edge.test.ts`; asercje z macierzy (komunikat ringu dopasowany dokładnie, nie `/ring/i`); komentarz nagłówka pliku. -- verify (2).
- [ ] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge` i przyrost bramki), liczby przypadków na plik, logi i czerwone testy w `## Verification`; przegląd verify (3) i zamknięcie pozycji mapy w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy przypadek `netflix-detail.edge.test.ts` ma `passed`, a `node tools/l3-fixture-cases.mjs <plik>` daje `executed` ≥ 4 dla `modal.html`, `title.html` i `watch-audio-subtitle.html` i brak linii `L3 FIXTURE-UNKNOWN`.
- Given ta gałąź, when biegnie `node --test tools/l3-mutation.test.mjs`, then kod 0, 5 testów `pass`, w tym nowy test ujemny `modal.html` i cztery dotychczasowe.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.10`, then ostatnia linia `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`), linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` z `<n>` ≥ 60 (44 + 16).
- Given ta gałąź, when czytamy `git diff --stat b1259439aa3fa9c2ace91ff57785c879644213e1`, then zmienione są tylko `layout.css`, `netflix-detail.edge.test.ts`, `tools/l3-mutation.test.mjs` i ten plan (plus `deferred-work.md`, gdy review odroczy znalezisko `medium`/`high`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Przypadki i pozycje mapy** (tytuły po angielsku, dev może je skrócić, sens zostaje). Plan zapisuje zamknięcie pozycji; mapę zmienia tylko ticket 14.

| Zestaw (pliki) | Przypadek | Pozycja mapy |
|---|---|---|
| `modal.html` | screen `modal`, `root: false` | `check-netflix-screens#3` |
| `modal.html` | ring na `play-button` w modalu bez klawisza (cel testu ujemnego) | — |
| `modal.html` | ruch: akcje w prawo do `none` i w lewo, w dół po treści do `none`, w górę na akcje; ring zawsze w modalu | — |
| `modal.html` | Back: 1 klik zamknięcia, brak ringu, `browse` w tym samym dokumencie | `check-netflix-screens#3` |
| `modal.html` | `history.back` zamyka modal: `browse` w tym samym dokumencie | `check-netflix-screens#3` |
| `modal.html` + `watch-audio-subtitle.html` | OK na `play-button` → `modalAction`, `watch`; Back → `history.back` → `modal`, ring na `play-button` | `check-netflix-screens#6` (część `modal`) |
| `browse.html` + `modal.html` | OK na karcie → `card`, modal z ringiem na `play-button`, ring w modalu przy strzałkach, Back → ring na tej samej karcie bez klawisza | `check-netflix-dpad#7` |
| `title.html` | screen `title`, `root: false` pod `/title/<id>` | `check-netflix-screens#4` |
| `title.html` | ring na `play-button` bez klawisza | — |
| `title.html` | ruch: akcja w prawo, w dół do treści, w górę na akcje; ring zawsze w modalu | — |
| `title.html` | Back: 1 klik `CLOSE`, brak ringu, potem `browse` (zastępnik zmienia adres, DW-229) | `check-netflix-screens#4` |
| `watch-audio-subtitle.html` | screen `watch`, `root: false` pod `/watch/<id>` | — (`#6` część `watch`: ticket 16) |
| `watch-audio-subtitle.html` | ring na zaznaczeniu napisów w otwartym panelu bez klawisza | — |
| `watch-audio-subtitle.html` | ruch w panelu: kolumna w dół i w górę do `none`, `right` `none`, `left` na zaznaczenie audio | — |
| `watch-audio-subtitle.html` | Back w panelu: zdarzenia wyjścia bez zaufania, ring na przycisku panelu w pasku, ruch po pasku; Back na pasku: brak ringu; `up` → `none` | — |

Razem 15 przypadków z Edge i 1 bez Edge. Na plik (`executed`): `modal.html` 7, `title.html` 4, `watch-audio-subtitle.html` 5, `browse.html` +1.

- Decision (2026-12-06 (auto), Plan 4.10): reguły `layout.css`. Sonda 1 bez reguł: `play-button` (pusty `a`) ma szerokość 0, więc `onScreen` stawia ring na `add-to-my-list`, a OK klika `add-to-my-list` (sonda 3). Treść modalu (40 × 40) stoi w linii akcji. Sonda 2 i 4 z dwiema regułami: ring na `play-button`, akcje w linii (`left` 8, 132, 176, 220, 264), `down` na treść, treść po jednej w linii (`down`/`up` po indeksie), `up` z pierwszej treści na akcję. Kierunek w pionie sprawdza indeks w DOM i dopasowanie selektora, nie `top`: `scrollIntoView` przesuwa dokument w pionie.
- Decision (2026-12-06 (auto), Plan 4.10): przejścia ekranów to zastępniki serwisu w stronie, jak podmiana `body` w 4.9. Sondy 1, 3, 4 (ALDER, baza): modal → Back → `browse`; `history.back` → `browse`; `title` → Back → `browse`; browse → OK na karcie → modal → Back → ring na tej samej karcie (`id` 2 przed i po); modal → OK na `play-button` → `watch` (`/watch/1`, `history.length` 3) → Back → `modal` z ringiem na `play-button`. Każdy przypadek: jeden `hello`, `errors` puste, ok. 1,1–1,4 s.
- Decision (2026-12-06 (auto), Plan 4.10): panel audio i napisów. Zrzut ma panel otwarty. Sonda 1 i 4: ring na zaznaczeniu napisów, `down`/`up` w kolumnie, `right` `none`, `left` na zaznaczenie audio, `up` z pierwszej pozycji `none`; Back: 4 zdarzenia wyjścia z `isTrusted: false`, zastępnik usuwa panel, ring na `control-audio-subtitle`; `right`/`left` po pasku; Back 2 chowa pasek bez ringu; `up` `none`. Bez reguł arkusza (pozycje panelu mają 690 px szerokości w oknie 746 px).
- Decision (2026-12-06 (auto), Plan 4.10): lokalne pomocniki w nowym pliku zamiast wspólnego modułu: przeniesienie `start`, `expectRing` i pozostałych z pliku 4.9 zmieniłoby plik, którego ten ticket nie zmienia. Powtórzenie (ok. 40 linii) to pozycja dla ticketu 15 (Refactor sweep).
- Decision (2026-12-06 (auto), Plan 4.10): przypadek ujemny verify (2) usuwa `play-button`: ekran zostaje `modal` (kontener modalu jest), a ring idzie na inną akcję (sonda 1), więc przypadek ringu jest czerwony, a przypadek ekranu zielony. Jeden bieg dziecka, bez kopii kontrolnej (jak 4.9).
- Decision (2026-12-06 (auto), Plan 4.10): czas bramki. Sondy: ok. 1,1–1,4 s na przypadek, więc `npm-test-edge` ok. +20 s, a `selftests` ok. +5 s (jedno dziecko Vitest): razem ok. +25 s. Czas nowych kroków jest zatwierdzony (Notes epiki 2026-12-03); dev mierzy krok `npm-test-edge`, `node --test tools/l3-mutation.test.mjs` i całą bramkę i podaje przyrost wobec 4.9 (suma kroków 1156,4 s). DW-410 (budżet bramki) nie jest częścią tego ticketu.
- Decision (2026-12-06 (auto), Plan 4.10): błędu drivera sondy nie znalazły. Gdy dev znajdzie przypadek, w którym driver łamie zachowanie L2: wpis `DW-NEW-4.10-<k>` w `deferred-work.md` z dowodem, bez zmiany drivera, a przypadek sprawdza tylko zachowanie, które zachodzi.

**Wyprowadzenie z L2 (czego L3 nie powtarza, z powodem):**
- Menu sezonów (`dropdown-toggle`, modal serialu) i `section-expand`, który znika po kliku: `modal.html` i `title.html` nie mają menu sezonów; znikanie to skrypt Netflixa.
- Treść modalu po 3 w wierszu z tolerancją 8 px: L2 ma prostokąty z zaślepki; arkusz L3 daje treść po jednej w linii.
- Modal otwarty myszą, ring pod modalem przed `screen`, modal bez przycisku dorysowany później: wymagają czasu rysowania Netflixa; L3 dokleja modal od razu.
- Prawdziwe zamknięcie modalu i przejście z `/title` na `/browse` (DW-229): to robi Netflix; L3 sprawdza klik `CLOSE` drivera i zmianę ekranu po zastępniku.
- Otwarcie panelu przez OK na przycisku w pasku z czekaniem 2 s (W1), nakładki (W6), wyjście z aplikacji (W8), ruchy trzymające pasek (W11) i panel, którego Netflix nie zamyka (12.14): zegary i zastępnik L2; zrzut ma panel już otwarty.
- Zaufane klawisze odtwarzacza (OK, ←/→ bez panelu i paska) i fakty odtwarzania: brak strumienia wideo (AD-19, „Czego L3 nie sprawdza”); fakty z modelu odtwarzacza robi ticket 17.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.10-dev-edge.vitest.json"` w `web/` -- expected: kod 0, wszystkie przypadki `passed`, 0 `skipped`; zapisać czas i liczbę testów.
- `node tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.10-dev-edge.vitest.json` -- expected: kod 0, `executed` ≥ 4 dla trzech plików, brak `L3 FIXTURE-UNKNOWN`; liczby na plik do planu.
- `node --test tools/l3-mutation.test.mjs` -- expected: kod 0, 5 `pass`, 0 `fail`; zapisać czas.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.10` -- expected: `GATE PASS`; jedyny pełny bieg `dotnet test` (z `--filter "Category!=Desktop"`); zapisać czas kroku `npm-test-edge`, `selftests` i całej bramki, linie `RUNNER vitest-edge`, `RUNNER node`, `DOTNET`, `MAP`, `EDGE`.
- Po bramce: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git diff --stat b1259439aa3fa9c2ace91ff57785c879644213e1` -- expected: tylko pliki z AC 4.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.10-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-screens.ps1` (kroki 3, 4, 6) i `tools/check-netflix-dpad.ps1` (krok 7) na koncie: `not-applicable`, powód `live checks off`. Edge z oknem, konto Netflix, aplikacja, prawdziwe odtwarzanie: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` i w dziecku `l3-mutation.test.mjs` to L3/L4 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, commit `b1259439aa3fa9c2ace91ff57785c879644213e1`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.10-plan-npmci.log`); `npm run contracts` kod 0 (`4.10-plan-contracts.log`); `npm run build:page` kod 0 (`4.10-plan-build.log`).
- Sondy (plik tymczasowy `web/page/edge/zz-probe-410.edge.test.ts`, usunięty, poza gitem): `npx vitest run --config vitest.edge.config.ts page/edge/zz-probe-410.edge.test.ts` cztery razy, kod 0 (`4.10-plan-probe-1.log` bez zmian arkusza, `-2.log` i `-4.log` z dwiema regułami dopisanymi na czas biegu i cofniętymi, `-3.log` bez reguł); wyniki w Design Notes.
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.10-plan-edge.vitest.json"`: kod 0, 41 s, 3 pliki, 44 testy `passed`; `l3-fixture-cases.mjs`: `modal.html`, `title.html`, `watch-audio-subtitle.html` po 0 `executed`; `4.10-plan-test-1.log`. Brak czerwonych testów.
- (2) `node --test tools/l3-mutation.test.mjs`: kod 0, 4 `pass`, 0 `fail`, 18,5 s; `4.10-plan-test-2.log`. Brak czerwonych testów.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b1259439aa3fa9c2ace91ff57785c879644213e1`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (arkusz, plik przypadków, test L4, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, `node --test` i bramki, bez TBD.
- Cztery sondy w headless Edge na fixture'ach (plik tymczasowy, usunięty) potwierdziły przed planem: brak szerokości `play-button` bez reguły arkusza (ring na `add-to-my-list`), ruch w modalu z dwiema nowymi regułami, Back i `history.back` modalu, Back na `title`, browse → modal → powrót ringu na kartę, modal → `watch` → Back → modal, ruch i Back w panelu audio i napisów oraz na pasku. Błędu drivera nie znaleziono.
- Testy bazowe: `npm run test:edge` kod 0 (44 passed, 41 s), `node --test tools/l3-mutation.test.mjs` kod 0 (4 pass, 18,5 s); logi `4.10-plan-test-1.log`, `4.10-plan-test-2.log`. Kod produktu bez zmian.
- Czas bramki: szacunek ok. +25 s (`npm-test-edge` ok. +20 s, `selftests` ok. +5 s); pomiar robi dev.
- Braki tekstu AD (do `Open`, bez zmiany AD): (1) AD-19 nie opisuje zastępników serwisu w stronie (usunięcie modalu i panelu, `pushState`/`popstate`, podmiana `body`) jako sposobu na przejście ekranów w jednym dokumencie; (2) AD-19 mówi „inne `Runtime.evaluate` harnessu służą tylko do asercji na DOM”, a przypadki L3 dają bodźce w stronie (jak w 4.9); (3) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a arkusz ma `display: block` treści modalu (miejsce, nie ukrycie).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.
