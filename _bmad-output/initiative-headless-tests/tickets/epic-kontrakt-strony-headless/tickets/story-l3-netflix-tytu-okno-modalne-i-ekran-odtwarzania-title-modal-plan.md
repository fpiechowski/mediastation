---
title: 'L3 Netflix: tytuł, okno modalne i ekran odtwarzania (title, modal, watch-audio-subtitle)'
type: feature
ticket: '10'
created: '2026-12-06'
status: built
baseline_revision: 'b1259439aa3fa9c2ace91ff57785c879644213e1'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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
- [x] `web/page/drivers/netflix/fixtures/layout.css` -- dodać `a[data-uia="play-button"] { display: inline-block; width: 120px; height: 40px; }` i `[data-uia="titleCard--container"] { display: block; width: 240px; height: 60px; }`; jedno zdanie w komentarzu nagłówka: akcje modalu w linii, treść modalu pod nimi, po jednej w linii. -- bez reguły przycisku ring w modalu nie staje na `play-button` (sonda 1).
- [x] `web/page/edge/netflix-detail.edge.test.ts` -- nowy plik: przypadki z tabeli „Przypadki i pozycje mapy” (Design Notes), lokalne pomocniki w stylu 4.9 (`start(file, path?)`, `screenOf`, `expectRing`, `key`, `bodyOf`, sondy `RingProbe` modalu, karty i panelu), zastępniki z macierzy, przypadek bez Edge „screens.json gives each fixture of this file the screen that its cases expect”; komentarz nagłówka pliku jak w 4.9 (co sprawdza, czego nie). -- verify (1), (3).
- [x] `tools/l3-mutation.test.mjs` -- piąty test „removing the play button of the modal gives a red ring case”: `makeFolder` z `['modal.html']` i zmianą `modal.html` (usuwa każdy `<a data-uia="play-button" …></a>`, asercja: usunięto ≥ 1), `runTracer` z `-t` tytułu zestawu `modal.html` na `page/edge/netflix-detail.edge.test.ts`; asercje z macierzy (komunikat ringu dopasowany dokładnie, nie `/ring/i`); komentarz nagłówka pliku. -- verify (2).
- [x] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge` i przyrost bramki), liczby przypadków na plik, logi i czerwone testy w `## Verification`; przegląd verify (3) i zamknięcie pozycji mapy w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy przypadek `netflix-detail.edge.test.ts` ma `passed`, a `node tools/l3-fixture-cases.mjs <plik>` daje `executed` ≥ 4 dla `modal.html`, `title.html` i `watch-audio-subtitle.html` i brak linii `L3 FIXTURE-UNKNOWN`.
- Given ta gałąź, when biegnie `node --test tools/l3-mutation.test.mjs`, then kod 0, 5 testów `pass`, w tym nowy test ujemny `modal.html` i cztery dotychczasowe.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.10`, then ostatnia linia `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`), linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` z `<n>` ≥ 60 (44 + 16).
- Given ta gałąź, when czytamy `git diff --stat b1259439aa3fa9c2ace91ff57785c879644213e1`, then zmienione są tylko `layout.css`, `netflix-detail.edge.test.ts`, `tools/l3-mutation.test.mjs` i ten plan (plus `deferred-work.md`, gdy review odroczy znalezisko `medium`/`high`).

## Implementation Notes

Dev 4.10 (bmad-build-auto, route `full`, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06). Baza `b1259439aa3fa9c2ace91ff57785c879644213e1`; kod w commicie `acc0e193`, poprawka review w następnym commicie tej gałęzi.

- `layout.css`: dwie reguły z planu (`a[data-uia="play-button"]` 120 × 40, `[data-uia="titleCard--container"]` block 240 × 60) i jedno zdanie w komentarzu nagłówka.
- `netflix-detail.edge.test.ts`: 15 przypadków z Edge i 1 bez Edge, w układzie z Design Notes. Lokalne pomocniki (`start`, `screenOf`, `nextScreen`, `expectRing`, `key`, `bodyOf`, `textOf`, `countOf`, `clicksOn`, zastępniki `countClicks` i `closeRemovesModal`) są powtórzone z pliku 4.9, jak zdecydował plan (pozycja dla ticketu 15). Nowy pomocnik `ringWhenSet`: panel audio i napisów dostaje ring na ticku runtime, nie w chwili komunikatu `screen`, więc przypadek czeka w stronie na ring (stan z górnym limitem 10 s, bez stałego czasu, DW-463). Ring modalu stoi od razu po `screen` i nie potrzebuje go.
- Odchylenia od planu (dwa, oba w granicach przypadku): (1) po `left` w panelu audio i napisów przypadek sprawdza kolumnę (`rowIndex`), nie położenie `left`: kolumny leżą jedna pod drugą w niestylowanym zrzucie (obie mają `left` 48), więc sprawdzenie `left` z planu było błędne; (2) przypadek `history.back` zamykający modal stoi w zestawie `modal.html` (jeden plik), nie w osobnym zestawie.
- Wynik pozycji mapy (mapę zmienia tylko ticket 14): `check-netflix-screens#3` (modal): przypadki ekranu `modal`, Back z jednym klikiem `CLOSE` i `history.back`; `check-netflix-screens#4` (title): przypadki ekranu `title` i Back z `browse`; część `modal` pozycji `check-netflix-screens#6`: przypadek modal → `watch` → Back → modal; `check-netflix-dpad#7`: przypadek karta → OK → modal → strzałki w modalu → Back → ring na tej samej karcie (ten sam `id`). Część `watch` pozycji `#6` zostaje dla ticketu 16.
- Przegląd verify (3), brak treści jednego zrzutu w asercjach: plik nie zawiera `aria-label`, `href`, tytułów, nazw ścieżek audio ani napisów ani stałych liczb elementów; liczby elementów idą z DOM (`countOf`, `rowSize`), literały to selektory drivera, adresy `/title/1` i `/watch/1` oraz nazwy ekranów z `screens.json`.
- Błędu drivera nie znaleziono. Nowych wpisów DW: brak.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 17 findings — high 0, medium 0, low 12, false 5, maybe-false 0 (rows below; lens: Blind Hunter 10, Edge Case Hunter 6, Verification Gap 0, Intent Alignment 1 opis)
- findings:
  - `[low]` `[reject]` (BH) regex `play-button` wymaga pustego `<a>` z `data-uia` jako pierwszym atrybutem — zrzut jest stały w repo (dopasowanie sprawdzone); przy zmienionym zrzucie test pada głośno na asercji „musi mieć co najmniej jeden przycisk”; ten sam wzorzec ma test 4.9; poprawka to nowa logika dla przypadku, którego nikt nie pokazał.
  - `[low]` `[reject]` (BH) test ujemny jest sprzężony z komunikatem `expectRing` — plan każe dopasować komunikat dokładnie, a nie `/ring/i`; sprzężenie jest zamierzone.
  - `[false]` `[reject]` (BH) test ujemny pokrywa tylko jeden selektor — verify (2) ticketu żąda jednego przypadku ujemnego na `modal.html`; więcej mutacji wykracza poza intencję.
  - `[low]` `[reject]` (BH) `nextScreen` zależy od tożsamości obiektów i liczników 1, 2 — działa (przypadki zielone w trzech biegach), `messages` zwraca te same obiekty; podwójna emisja `screen` to hipoteza bez dowodu.
  - `[low]` `[reject]` (BH) `ringWhenSet`: rAF, cichy limit, lokalny pomocnik — limit kończy się komunikatem `ring.count 0` w `expectRing`, czytelnym; lokalność pomocników to decyzja planu (ticket 15).
  - `[false]` `[reject]` (BH) komentarz arkusza obiecuje więcej niż reguły — pozostałe akcje i treść mają rozmiar z reguł `button, [role="button"]` (`span role=button`, `button`), co sprawdził też lens Verification Gap; długa linia komentarza to kosmetyka.
  - `[low]` `[reject]` (BH) luki pokrycia (Back bez modalu, OK na pozycji panelu, panel bez zaznaczenia) — to zachowanie L2 albo poza planem (Design Notes „Wyprowadzenie z L2”); intencja nie wymaga ich w L3.
  - `[false]` `[reject]` (BH) zbędny `describe` ze `screens.json` — przypadek bez Edge jest wymagany przez plan i zadanie 2 (jak w 4.9).
  - `[false]` `[reject]` (BH) Back panelu zależy od miejsca zdarzeń wyjścia — przypadek zielony; zdarzenia wyjścia idą na panelu (plan, Design Notes), a test mierzy właśnie to.
  - `[low]` `[reject]` (BH) `run` na poziomie modułu bez zamknięcia poprzedniego — żaden przypadek nie woła `start` dwa razy; wzorzec jak w 4.9.
  - `[low]` `[reject]` (EC) ostatni element kolumny wybrany albo jedna kolumna — zależy od innego zrzutu niż ten w repo; poprawka dodaje gałęzie; zrzut `watch-audio-subtitle.html` jest stały.
  - `[low]` `[patch]` (EC) ring przycisku panelu czytany raz po `back` bez czekania na tick — pod obciążeniem (DW-463) możliwy fałszywy czerwony; poprawka: `ringWhenSet(current, BAR_PROBE)` (jedna linia), zastosowana.
  - `[low]` `[reject]` (EC) „brak ringu” czytany raz po `screen` — `onBack` zdejmuje ring synchronicznie, a `browse` bez klawisza go nie stawia; wynik deterministyczny.
  - `[low]` `[reject]` (EC) `listedScreen` czyta `screens.json` z repo, nie z `MS_FIXTURE_DIR` — ta sama pomoc jest w 4.9; test mutacji też liczy według `screens.json` z repo.
  - `[low]` `[reject]` (EC) regex `play-button` — jak pierwszy wiersz BH.
  - `[false]` `[reject]` (EC) komunikat testu ujemnego byłby „not on one element” — sprawdzone w biegu: ring stoi na `add-to-my-list` (count 1), komunikat to „the ring is not on a play”.
  - `[low]` `[reject]` (IA) opis, nie zalecenie: przejścia ekranów to zastępniki serwisu, driver mierzy się na własnej powierzchni — to decyzja planu (Design Notes, zastępniki jak w 4.9), a luka tekstu AD-19 jest w `Open`.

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

**Record dev (ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Bieg 1, commit `acc0e19370d2530951b96bbc4040be6a80f81d79`: `npm run test:edge` (JSON `4.10-dev-edge.vitest.json`) kod 0, 4 pliki, 60 testów `passed`, 56,0 s testów (log `4.10-dev-test-1.log`); `node tools/l3-fixture-cases.mjs` kod 0: `modal.html` 7, `title.html` 4, `watch-audio-subtitle.html` 5, `browse.html` 10 `executed`, brak `L3 FIXTURE-UNKNOWN`.
- Bieg 2, ten sam commit: `node --test tools/l3-mutation.test.mjs` kod 0, 5 `pass`, 0 `fail`, 23,9 s (`4.10-dev-test-2.log`); nowy test ujemny: usunięto 1 przycisk, przypadek ringu `failed` z „the ring is not on a play”, przypadek ekranu `passed`, `modal.html` `executed` 5.
- Bieg 3, ten sam commit: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.10` kod 0, `GATE PASS`, 1258 s ściany (z czekaniem na zamek `Local\MediaStation.Gate`: inny bieg bramki, ticket 4.13), suma kroków 1128,3 s (log `4.10-dev-test-3.log`); `npm-typecheck` 2,2 s, `npm-test` 17,4 s, `dotnet-test` 144,0 s (`--filter "Category!=Desktop"`), `npm-test-edge` 64,6 s, `selftests` 482,1 s; linie `DOTNET passed=6339 failed=0 skipped=0 desktopExcluded=110`, `RUNNER vitest-edge passed=60 failed=0 skipped=0`, `RUNNER node passed=114 failed=0 skipped=0`, `RUNNER vitest passed=2476`, `CHECKS runs=14 failed=0 deferred=0`, `EDGE version=158.0.4370.61`, `MAP covered=2 live-only=252 gap=31`. Procesy `msedge.exe` z `ms-l3-edge-*` po bramce: 0.
- Poprawka z przeglądu (jedna linia w `netflix-detail.edge.test.ts`: `ringWhenSet` dla przycisku panelu) i ponowne biegi na commicie poprawki: `npm run test:edge` kod 0, 60 `passed`, 54,0 s (`4.10-dev-test-4.log`, JSON `4.10-dev-edge2.vitest.json`; liczby na plik te same); `node --test tools/l3-mutation.test.mjs` kod 0, 5 `pass` (`4.10-dev-test-5.log`). Bramki nie powtarzano: poprawka dotyczy jednej linii pliku `*.edge.test.ts`, który bramka biegnie w kroku `npm-test-edge` (powtórzony wyżej).
- Czerwone testy: brak w żadnym biegu.
- Przyrost czasu bramki (zatwierdzony w Notes epiki): `npm-test-edge` ok. +15 s (testy 41 s → 54–56 s w jednym biegu), `selftests` ok. +5,5 s (test mutacji 18,5 s → 23,9 s); razem ok. +20 s wobec bazy planu (szacunek planu +25 s). Suma kroków bramki 1128,3 s wobec 1156,4 s z 4.9: niższa, bo obciążenie maszyny różni się między biegami; przyrost czystego kroku widać tylko w pomiarach pojedynczych kroków.
- `git diff --stat b1259439aa3fa9c2ace91ff57785c879644213e1`: `layout.css`, `netflix-detail.edge.test.ts`, `tools/l3-mutation.test.mjs` i ten plan.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `b1259439aa3fa9c2ace91ff57785c879644213e1`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (arkusz, plik przypadków, test L4, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, `node --test` i bramki, bez TBD.
- Cztery sondy w headless Edge na fixture'ach (plik tymczasowy, usunięty) potwierdziły przed planem: brak szerokości `play-button` bez reguły arkusza (ring na `add-to-my-list`), ruch w modalu z dwiema nowymi regułami, Back i `history.back` modalu, Back na `title`, browse → modal → powrót ringu na kartę, modal → `watch` → Back → modal, ruch i Back w panelu audio i napisów oraz na pasku. Błędu drivera nie znaleziono.
- Testy bazowe: `npm run test:edge` kod 0 (44 passed, 41 s), `node --test tools/l3-mutation.test.mjs` kod 0 (4 pass, 18,5 s); logi `4.10-plan-test-1.log`, `4.10-plan-test-2.log`. Kod produktu bez zmian.
- Czas bramki: szacunek ok. +25 s (`npm-test-edge` ok. +20 s, `selftests` ok. +5 s); pomiar robi dev.
- Braki tekstu AD (do `Open`, bez zmiany AD): (1) AD-19 nie opisuje zastępników serwisu w stronie (usunięcie modalu i panelu, `pushState`/`popstate`, podmiana `body`) jako sposobu na przejście ekranów w jednym dokumencie; (2) AD-19 mówi „inne `Runtime.evaluate` harnessu służą tylko do asercji na DOM”, a przypadki L3 dają bodźce w stronie (jak w 4.9); (3) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a arkusz ma `display: block` treści modalu (miejsce, nie ukrycie).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.

### Dev (bmad-build-auto, route `full`, review `thorough`), 2026-12-06, ALDER

Status: built.

- Zmiana: nowy plik `web/page/edge/netflix-detail.edge.test.ts` (15 przypadków z Edge i 1 bez Edge: `modal` 5, trzy przypadki w jednym dokumencie, `title` 4, panel audio i napisów 4), dwie reguły `layout.css` i piąty test `tools/l3-mutation.test.mjs` (usunięcie `play-button` w kopii `modal.html` daje czerwony przypadek ringu przy zielonym przypadku ekranu).
- Pliki: `web/page/drivers/netflix/fixtures/layout.css` (dwie reguły rozmiaru i zdanie w nagłówku), `web/page/edge/netflix-detail.edge.test.ts` (nowy), `tools/l3-mutation.test.mjs` (piąty test), ten plan.
- Przegląd: 4 soczewki (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment), 17 wierszy w dzienniku: zastosowana 1 poprawka (`patch`, `low`: ring przycisku panelu czeka na stan przez `ringWhenSet`), 0 odroczonych, 16 odrzuconych z powodem w dzienniku. `followup_review_recommended: false`: poprawek `high` 0, `medium` 0.
- Weryfikacja: patrz „Record dev” w `## Verification`: `test:edge` 60 `passed`, test mutacji 5 `pass`, bramka `GATE PASS` (`vitest-edge passed=60 failed=0 skipped=0`). Pozycje żywe: `not-applicable`, powód `live checks off`.
- Czas bramki: przyrost ok. +20 s (`npm-test-edge` +15 s, `selftests` +5,5 s). Nie ma wpisu DW-410.
- Ryzyka: (1) przypadki panelu audio i napisów zależą od ringu stawianego na ticku runtime; `ringWhenSet` czeka na stan, ale pod dużym obciążeniem (DW-463) limit 10 s strony może się skończyć; (2) przejścia ekranów to zastępniki serwisu, więc L3 nie sprawdza prawdziwego zamknięcia modalu i zmiany adresu (DW-229): to zachowanie Netflixa.
- Open (do Ticket Lead): braki tekstu AD-19, bez zmiany AD: (1) AD-19 nie opisuje zastępników serwisu w stronie jako sposobu na przejście ekranów w jednym dokumencie; (2) AD-19 mówi „inne `Runtime.evaluate` harnessu służą tylko do asercji na DOM”, a przypadki L3 dają bodźce w stronie (jak w 4.9); (3) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a arkusz ma `display: block` treści modalu. Powtórzone pomocniki z 4.9 (ok. 40 linii) to pozycja dla ticketu 15. `process:` brak. Sesje własne: brak (cztery subagenty przeglądu).
