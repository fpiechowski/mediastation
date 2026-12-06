---
title: 'L3 Netflix: ekrany przeglądania (browse, browse-progress-row, profiles, login, search)'
type: feature
ticket: '9'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: '45de57947e947228c7076939f317aee83de94910'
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

**Problem:** Kontrakt drivera Netflixa w prawdziwym Edge ma dziś tylko tracer na `browse.html` (ticket 4.4). Ekrany `profiles`, `login`, `search` i `browse-progress-row` nie mają przypadku L3, a siedem pozycji mapy (`check-netflix-screens#1`, `#2`, `#5`, `#8`, `check-netflix-dpad#3`, `#4`, `#5`) ma status `gap` z właścicielem tej epiki (Done when 2 i 6, R9).

**Approach:** Nowy plik `web/page/edge/netflix-browsing.edge.test.ts`: dla każdego z pięciu fixture'ów cztery przypadki (nazwa ekranu, ring na widocznym elemencie, kierunek ruchu, Back) przez `fixtureSuite`/`fixtureCase`, plus przypadek „bramka, potem browse w jednym dokumencie”. Ogólne kroki (stan ringu, `action`, `back`, zegar strony, spoczynek animacji) idą do nowego modułu `web/page/edge/page-steps.ts`. `layout.css` dostaje reguły układu dla rzędów, wyników i propozycji wyszukiwania. Przypadek ujemny (verify 2) to nowy test w `tools/l3-mutation.test.mjs`.

## Boundaries & Constraints

**Always:**
- Każdy przypadek z Edge powstaje przez `fixtureSuite`/`fixtureCase` (`web/page/edge/fixture-cases.ts`) z listą plików, na których stoi. Jeden start Edge na przypadek (`launchEdge` w przypadku, `close` w `afterEach`, jak w `netflix.edge.test.ts`). Każdy przypadek kończy `expect(run.errors).toEqual([])`.
- Asercje tylko na zachowanie (AD-19, „Przypadek L3 nie zależy od treści zrzutu”): nazwa i `root` ekranu, selektor drivera, na którym stoi ring (np. `button[data-uia^="profile-selector+tile-"]`, `a[data-uia$="-card"]` w `[data-uia^="carousel-row-section"]`), położenie ringu w oknie, pozycja względem poprzedniej (indeks w kolejności DOM rzędu, `left`, `top`, środek x), `target` z `actionResult`, `handled` z `backResult`. Bez `aria-label`, `href`, tytułów, nazw profili i stałych liczb kart; pętle po kartach mają górną granicę z DOM (liczba elementów rzędu), nie z literału.
- Nazwa ekranu: równa wpisowi `screens.json` danego pliku i literałowi oczekiwanemu (jak `listedScreen` w `netflix.edge.test.ts`).
- Wait na zdarzenie albo stan, nigdy stały czas jako warunek (DW-463, reguła z ticketu 3): `waitMessage`, `settle`, zdarzenie `Emulation.virtualTimeBudgetExpired`, obietnica w stronie z limitem. Termin 10 s ekranu `login` biegnie na wirtualnym zegarze strony (`Emulation.setVirtualTimePolicy`, `policy: 'advance'`, `budget`), nie na zegarze ściany.
- Back to koperta `{ v: 1, type: 'back', id, payload: null }` przez `run.deliver`; odpowiedź to `backResult` z tym samym `id`. Klawisze `action`: tylko `up`, `down`, `left`, `right`, `ok` (`web/page/runtime/runtime.ts:70`).
- Bodźce testu w stronie (słuchacz kliku, zastępnik karuzeli, podmiana `body`) idą przez `run.cdp.evaluate` przed akcją, jak w przypadku zaufanych klawiszy 4.4. Klik linku `nav-home` w przypadku Back na `search` słuchacz anuluje (`preventDefault`), jak L2.
- `layout.css`: tylko rozmiar i miejsce, bez `url(`, `@import`, `//`, `display: none` i słowa `visibility` (strażnik `fixture-guard.test.ts:23-31`).
- Pliki `.ts` i `.mjs` jak dziś w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku.

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs` i pomocnika profilu (ticket 4.12 biegnie obok), `web/page/edge/harness.ts`, `web/page/edge/fixture-cases.ts`, `web/page/edge/netflix.edge.test.ts`, `web/vitest.edge.config.ts`, `web/package.json`.
- Zmiana drivera (`web/page/drivers/netflix/*.ts`), runtime (`web/page/runtime/`) i plików HTML fixture'ów. Zmiana `screens.json` (pięć wpisów jest i są poprawne: `browse`, `browse`, `profiles`, `error`, `search`).
- Zmiana `tools/coverage-map.json` (tylko ticket 14), `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `ci.yml`, architektury, starych wpisów DW. Wpis DW-410.
- OK na karcie (nawigacja na `/browse?jbv=…`, którą `Fetch` blokuje). Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `profiles.html`, start | adres `startUrl`, bez klawisza | `screen {profiles, root:true}`; ring na pierwszym kafelku `profile-selector+tile-` w oknie | — |
| `profiles.html`, ruch | `right` do `none`, `left`, `up`, `down` | każde `right` z `ring`: następny kafelek (indeks +1, `left` większy); na końcu `none`; `left` wraca o jeden; `up`/`down`: `none`, ring stoi | — |
| Bramka, potem browse | `profiles.html`, zastępnik: klik kafelka podmienia `body` na `body` z `browse.html`; `ok` | `actionResult {tile}`; w tym samym dokumencie `screen {browse, root:true}`; potem `right` stawia ring na widocznej karcie | — |
| `browse.html` | pierwsze `right`; potem `right`, `down`, `up`, `up` z pierwszego rzędu | ring na widocznej karcie rzędu z przyciskiem `carousel-hawkins-right-button` o szerokości > 0; `right`: indeks +1 w rzędzie; `down`: karta następnego rzędu, różnica środka x ≤ 150 px; `up`: z powrotem do rzędu wyżej; `up` z pierwszego rzędu: element w `[data-uia="navigation"]` | — |
| `browse-progress-row.html`, karuzela | zastępnik karuzeli z przejściem CSS `transform`; `down` aż ring na rzędzie z `progress-card`; `right` aż `none`, potem `left` aż `none` | każde `ring`: indeks ±1 w rzędzie, w spoczynku ring w oknie; co najmniej jeden klik przycisku w każdą stronę; liczba `transitionend` (`transform`) ≥ 1 | brak rzędu z `progress-card` w granicy liczby rzędów: czerwony przypadek |
| `search.html` | adres `/search?q=<x>`; pierwsze `right`; `right`, `left`, `down`, `up` do propozycji i nagłówka | `screen {search, root:false}`; ring na widocznej karcie `[data-uia="gallery"]`; ruch w wierszu, do następnego wiersza, `up` z pierwszego wiersza: `a[data-uia="search-suggestion-item-link"]`, następne `up`: element w `[data-uia="navigation"]` | — |
| `search.html`, Back | ring na karcie, `back` | `backResult {handled:true}`; jeden klik `nav-home`; brak ringu | — |
| `login.html` | adres `/login`; zegar strony do 9,5 s, potem do 11 s | do 9,5 s brak `screen` i ringu, strzałki `none`; do 11 s `screen {error, root:true}` i ring na `button[data-uia="continue-button"]`; strzałki `none`, ring stoi; Back `{handled:false}` przed i po terminie | `performance.now()` po `hello` ≥ 9500: czerwony przypadek z komunikatem |
| `profiles`/`browse`/`browse-progress-row`, Back | ring stoi, `back` | `{handled:false}`, ring na tym samym elemencie | — |
| Przypadek ujemny (verify 2) | kopia `profiles.html` bez kafelków `profile-selector+tile-` w folderze tymczasowym, `MS_FIXTURE_DIR`, zestaw `profiles.html` nowego pliku | dziecko Vitest kończy się kodem ≠ 0; przypadek ringu `failed` z komunikatem o ringu; przypadek ekranu `passed`; `profiles.html` ma `executed` > 0 | — |

</intent-contract>

## Code Map

- `web/page/edge/harness.ts` (tylko do odczytu) -- `launchEdge` `:231`, `EdgeRun` `:82-118` (`openFixture` z `url`, `edit`, `fixturesDir`; `waitMessage`, `deliver`, `sendAction`, `settle`, `messages`, `errors`, `cdp`), `fixtureSource` `:147`, linia `EDGE version=` `:529`. Klient w trybie `fixture` przepuszcza `Emulation.*` i `Runtime.evaluate` (`tools/cdp.mjs:122-138`).
- `web/page/edge/fixture-cases.ts` (tylko do odczytu) -- `fixtureSuite`, `fixtureCase`: `task.meta.fixtures`, z `MS_FIXTURE_DIR` przypadek tylko dla folderu z wszystkimi plikami.
- `web/page/edge/netflix.edge.test.ts` (tylko do odczytu; czyta go `tools/l3-mutation.test.mjs`) -- wzór: `RING_PROBE` `:51-65` (ring = jedyny element z inline `box-shadow`), `listedScreen` `:85-90`, `afterEach` z `close` `:29-37`, przypadek folderu bez Edge `:195-203` (plik nigdy nie zostaje bez przypadku).
- `web/page/runtime/screen.ts:13,80-84` -- `UNRECOGNIZED_AFTER_MS = 10_000`: nierozpoznany ekran zgłasza `{error, root:true}`; termin startuje przy pierwszym sprawdzeniu (ok. 100 ms po starcie runtime).
- `web/page/runtime/runtime.ts:155-192` -- `action` (klawisze `:70`; zły klucz to `deliver` = `error` bez `actionResult`), `back` → `backResult {handled}`. `web/page/runtime/focus.ts:168-172` -- `isInView`: szerokość > 0, `left ≥ 0`, `right ≤ innerWidth`; `set` woła `scrollIntoView`.
- `web/page/drivers/netflix/driver.ts` (tylko do odczytu) -- selektory `:35-68` (`ROW`, `CARD`, `NAV`, `SUGGESTION`, `GALLERY`, `TILE`, `LOGIN_ACTION`, `GATE`, `MEMBER_PAGE`); `carouselTravel` `:204-226` (czyta `getAnimations({subtree:true})` i inline `transform` toru), `page()` klika `carousel-hawkins-*-button` o szerokości > 0 `:249-254`; `pageRows` `:271-278`; Back na `search` klika `nav-home` (`:801-810`), na ekranach `root` zwraca `false` (`:777`).
- `web/page/drivers/netflix/fixtures/layout.css` -- dziś 9 reguł; rząd `[data-uia^="carousel-row-section"] { display: block; height: 160px; }`; brak reguł dla `[data-uia="gallery"]`, `[data-uia="suggestion-list-section"]` i `a[data-uia="search-suggestion-item-link"]` (propozycje mają dziś szerokość 0, wyniki stoją po jednym w wierszu).
- `web/page/drivers/netflix/fixture-guard.test.ts:23-31` -- strażnik arkusza (tylko do odczytu).
- `web/page/drivers/netflix/{screens,focus-gate,focus-header,focus-progress-row,back,action-target,text-focus,driver}.test.ts` -- L2 tych ekranów, źródło przypadków (Design Notes, „Wyprowadzenie z L2”).
- `tools/l3-mutation.test.mjs` -- `makeFolder` `:47-55` (zmienia tylko `browse.html`), `runTracer` `:58-66` (stały `TEST_FILE`), `assertion`, `counts`; trzy testy 4.5 bez zmian oczekiwań.
- `tools/l3-fixture-cases.mjs` (tylko do odczytu) -- liczba przypadków na plik z raportu JSON: `node tools/l3-fixture-cases.mjs <report.json>`.
- Bramka (tylko do odczytu): krok `npm-test-edge` biegnie wszystkie `*.edge.test.ts`; krok `selftests` biegnie `node --test tools/*.test.mjs`. Nic w repo nie przypina liczby plików ani przypadków L3.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/fixtures/layout.css` -- do reguły rzędu dopisać `overflow: hidden`; nowe reguły: `[data-uia="gallery"] { display: flex; flex-wrap: wrap; }`, `[data-uia="suggestion-list-section"] { display: flex; }`, `a[data-uia="search-suggestion-item-link"] { display: block; flex: none; width: 160px; height: 32px; margin-right: 8px; }`; komentarz nagłówka: rząd przycina tor jak serwis -- ring zostaje w oknie bez przewijania dokumentu w bok; wyniki w siatce i propozycje w linii jak w L2.
- [ ] `web/page/edge/page-steps.ts` -- nowy moduł (poza `tsc`, jak `harness.ts`): `ringState(run, selectors)` (jedyny element z inline `box-shadow`: liczba, zgodność z selektorem, `left`/`right`/`top`/środek x, `innerWidth`, indeks w kolejności DOM w najbliższym przodku z listy, `data-uia`), `act(run, key)` (`sendAction`, `actionResult` z tym `id`, `settle`; zwraca wynik `deliver`, `target`, ring), `back(run)` (koperta `back`, `backResult`), `advancePageClock(run, untilMs)` (czyta `performance.now()`, `Emulation.setVirtualTimePolicy` z `budget = untilMs - teraz`, czeka na `Emulation.virtualTimeBudgetExpired` z limitem; `budget ≤ 0` to błąd z komunikatem), `waitAnimationsAtRest(run)` (obietnica w stronie: brak animacji `running`, potem dwie klatki; limit 15 s). -- wspólne kroki dla tego ticketu i ticketów 10, 11, 16.
- [ ] `web/page/edge/netflix-browsing.edge.test.ts` -- przypadki z tabeli „Przypadki i pozycje mapy” (Design Notes), zastępnik karuzeli i podmiana bramki (Design Notes), przypadek bez Edge „screens.json gives each fixture of this file the screen that its cases expect”. -- verify (1), (3).
- [ ] `tools/l3-mutation.test.mjs` -- `makeFolder` z nazwą pliku zmienianego (domyślnie `browse.html`), `runTracer` z plikiem testów (domyślnie `TEST_FILE`); nowy test „removing the element that the driver rings gives a red ring case”: kopia `profiles.html` bez każdego `<button data-uia="profile-selector+tile-"…></button>` (asercja: usunięto ≥ 1), dziecko na `page/edge/netflix-browsing.edge.test.ts` z `-t` tytułu zestawu `profiles.html`; asercje z macierzy; komentarz nagłówka pliku. -- verify (2).
- [ ] Ten plan -- komendy, kody wyjścia, commit, czasy, liczby przypadków na plik, logi i czerwone testy w `## Verification`; przegląd verify (3) (lista przypadków i jej asercji bez treści zrzutu) w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy przypadek `netflix-browsing.edge.test.ts` ma `passed`, a `node tools/l3-fixture-cases.mjs <plik>` daje `executed` ≥ 4 dla `browse.html`, `browse-progress-row.html`, `profiles.html`, `login.html` i `search.html` i brak linii `L3 FIXTURE-UNKNOWN`.
- Given ta gałąź, when biegnie `node --test tools/l3-mutation.test.mjs`, then kod 0, 4 testy `pass`, w tym nowy test ujemny i trzy testy 4.5.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.9`, then ostatnia linia `GATE PASS`, linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` z `<n>` ≥ 22 + 22, a `inventory\vitest-edge.jsonl` ma rekordy `PASS` przypadków nowego pliku.
- Given ta gałąź, when czytamy `git diff --stat 45de57947e947228c7076939f317aee83de94910`, then zmienione są tylko `layout.css`, `page-steps.ts`, `netflix-browsing.edge.test.ts`, `tools/l3-mutation.test.mjs` i ten plan.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Przypadki i pozycje mapy** (zestaw = `fixtureSuite` z plikami; tytuły po angielsku, dev może je skrócić, sens zostaje). Plan zapisuje zamknięcie pozycji mapy; mapę zmienia tylko ticket 14.

| Zestaw (pliki) | Przypadek | Pozycja mapy |
|---|---|---|
| `profiles.html` | screen `profiles`, `root: true` | `check-netflix-screens#1` |
| `profiles.html` | ring na pierwszym widocznym kafelku bez klawisza | `check-netflix-screens#1` |
| `profiles.html` | ruch: kafelek w prawo i w lewo, `up`/`down` stoją, krawędź `none` | — |
| `profiles.html` | Back `{handled:false}`, ring stoi | — |
| `profiles.html` + `browse.html` | OK na kafelku → `tile`, potem `screen {browse, root:true}` w tym samym dokumencie, `right` stawia ring na karcie | `check-netflix-screens#2` |
| `browse.html` | screen `browse`, `root: true` | `check-netflix-screens#2` |
| `browse.html` | pierwszy klawisz: ring na widocznej karcie rzędu z prawym przyciskiem o szerokości > 0 | `check-netflix-dpad#3` |
| `browse.html` | ruch: w rzędzie, `down` ≤ 150 px w x, `up` z powrotem, `up` z pierwszego rzędu do nagłówka | `check-netflix-dpad#4` |
| `browse.html` | Back `{handled:false}`, ring stoi | — |
| `browse-progress-row.html` | screen `browse`, `root: true` | — |
| `browse-progress-row.html` | pierwszy klawisz: ring na widocznej karcie | — |
| `browse-progress-row.html` | ruch o tytuły po rzędzie `progress-card` z prawdziwym przejściem CSS, ring w oknie w spoczynku po każdym kroku | `check-netflix-dpad#5` |
| `browse-progress-row.html` | Back `{handled:false}`, ring stoi | — |
| `search.html` | screen `search`, `root: false` pod adresem `/search?q=<x>` | `check-netflix-screens#5` |
| `search.html` | pierwszy klawisz: ring na widocznej karcie wyników | — |
| `search.html` | ruch: w wierszu wyników, do następnego wiersza, do propozycji, do nagłówka | — |
| `search.html` | Back `{handled:true}`, jeden klik `nav-home`, brak ringu | `check-netflix-screens#5` |
| `login.html` | `error`, `root: true` między 9,5 s a 11 s zegara strony, wcześniej brak `screen` | `check-netflix-screens#8` |
| `login.html` | ring na `continue-button` po terminie, bez klawisza | — |
| `login.html` | strzałki `none` przed terminem (bez ringu) i po nim (ring stoi) | — |
| `login.html` | Back `{handled:false}` przed terminem i po nim | — |

Razem 21 przypadków z Edge i 1 bez Edge. Na plik: `profiles.html` 5, `browse.html` 5, `browse-progress-row.html` 4, `search.html` 4, `login.html` 4 (plus przypadki 4.4 w `netflix.edge.test.ts`: `browse.html` 4, `browse-progress-row.html` 1).

- Decision (2026-12-06 (auto), Plan 4.9): termin 10 s `login` (DW-463) na wirtualnym zegarze strony. Sonda planu na ALDER (`4.9-plan-probe-1.log`, `-2.log`): `performance.now()` po `hello` 121–143 ms; budżet do 9,5 s: brak `screen`; budżet +1,5 s: `{error, root:true}` i ring na `continue-button`; cały przypadek ok. 1,1–1,8 s ściany. Przedział 9,5–11 s sprawdza „ok. 10 s po `hello`” (termin startuje ok. 100 ms po starcie runtime). Zegar wirtualny zostaje w tej przeglądarce, więc każdy przypadek `login` ma własny Edge (reguła pliku i tak: jeden Edge na przypadek).
- Decision (2026-12-06 (auto), Plan 4.9): `check-netflix-dpad#5` wymaga „prawdziwej transycji CSS”, a oczyszczony zrzut nie ma skryptu karuzeli Netflixa. Przypadek instaluje w stronie zastępnik karuzeli: klik przycisku `carousel-hawkins-right-button`/`-left-button` rzędu przesuwa tor `[data-uia="carousel-scroller"]` inline: `transition: transform 600ms linear` i `transform: translateX(-<przesunięcie>px)`; krok = odległość dwóch pierwszych kart, strona = max(1, liczba kart mieszczących się w rzędzie − 1), przesunięcie w [0, szerokość toru − szerokość rzędu]. Driver czyta wtedy prawdziwe `getAnimations` i obliczony `transform` (`carouselTravel`). Sonda planu: 8 × `right` i 8 × `left` po jednym tytule, 3 kliki w każdą stronę, ring w oknie w spoczynku po każdym kroku, `errors` puste. Przejście potwierdzają zdarzenia `transitionrun`/`transitionend` na torach (licznik w stronie), nie odczyt w chwili. Spoczynek: `waitAnimationsAtRest`.
- Decision (2026-12-06 (auto), Plan 4.9): `check-netflix-screens#2` („browse po klikach sondy na bramce”) to jeden dokument: zastępnik w stronie na klik kafelka (słuchacz `click` w fazie przechwycenia, `setTimeout(0)`) podmienia `body` na zawartość `<body>` pliku `browse.html` z `fixtureSource('netflix').dir`. Sonda planu (`4.9-plan-probe-3.log`): `ok` → `tile`, potem `screen {browse, root:true}`, `right` → ring na karcie, `errors` puste. OK na kafelku zapisuje `localStorage` (`driver.ts:348`); każdy przypadek ma świeży profil Edge.
- Decision (2026-12-06 (auto), Plan 4.9): reguły `layout.css`. Bez `overflow: hidden` rzędu `scrollIntoView` przesuwa cały dokument w bok i `up` z rzędu po ruchu daje `none` (sonda 1: `scrollX` 797). Z regułą dokument stoi (`scrollX` 0), a `up` wraca do rzędu wyżej (sonda 2). Siatka wyników i linia propozycji dają ruch w wierszu wyników i `up` do propozycji, jak L2 (sonda 2). Istniejące przypadki 4.4 nie zależą od tych reguł; potwierdza je bieg `npm run test:edge`.
- Decision (2026-12-06 (auto), Plan 4.9): przypadek ujemny verify (2) usuwa kafelki profili: ekran zostaje `profiles` (`GATE` widzi `profile-selector`), a ringu nie ma (sonda 2: `count 0`, `right` → `none`). Test idzie do `tools/l3-mutation.test.mjs` (to L4 z dzieckiem Vitest i `MS_FIXTURE_DIR`, ticket 4.5); `-t` ogranicza dziecko do zestawu `profiles.html`. Jeden bieg dziecka, bez kopii kontrolnej: zielony przypadek ekranu w tym samym biegu pokazuje, że harness działa, a zielony przebieg tego zestawu na repo daje bramka.
- Decision (2026-12-06 (auto), Plan 4.9): błędu drivera sondy nie znalazły. Gdy dev znajdzie przypadek, w którym driver łamie zachowanie L2: wpis `DW-NEW-4.9-<k>` w `deferred-work.md` z dowodem, bez zmiany drivera (poza epiką), a przypadek sprawdza tylko zachowanie, które zachodzi; zapis w Implementation Notes.
- Decision (2026-12-06 (auto), Plan 4.9): jeden Edge na przypadek (izolacja `localStorage`, `sessionStorage` i zegara wirtualnego). Czas: sonda ok. 1,0–1,8 s na przypadek, więc krok `npm-test-edge` ok. +27 s, a krok `selftests` ok. +4 s (jedno dziecko Vitest). Szacunek bramki: 1093 s (4.8) + ok. 31 s = ok. 1124 s, poniżej progu 1146 s (1026 + 120; Notes epiki 2026-12-03, 2026-12-06). Dev mierzy krok `npm-test-edge` i `node --test tools/l3-mutation.test.mjs` przed bramką. Gdy szacunek albo bieg bramki da więcej niż 1146 s: najpierw jeden Edge na zestaw (`beforeAll`/`afterAll`, każdy przypadek `openFixture` i odczyt `messages` od znacznika) dla zestawów bez `login`, potem nowy pomiar; dalej ponad progiem: `Status: blocked` z pytaniem do Epic Leada.

**Wyprowadzenie z L2 (czego L3 nie powtarza, z powodem):**
- OK na karcie (`/browse?jbv=…`): prawdziwa nawigacja, a harness przepuszcza tylko dokument fixture'u i arkusz (`failRequest`); L2 anuluje klik.
- Dokładny cel nagłówka (`nav-home` kontra `nav-series`) i wyniki po 6 w wierszu: L2 ma prostokąty z zaślepki 1920 px; L3 sprawdza rodzaj celu (element w `[data-uia="navigation"]`), nie który.
- Pole wyszukiwania otwarte i zamknięte (inline `visibility` w L2), słuchacz „ikona otwiera pole”, wpisana wartość i adres z wartości (`check-netflix-screens#5`, część „ikona i wpisana wartość”): to skrypt Netflixa; L3 sprawdza ekran pod adresem wyszukiwania i Back.
- Zapamiętany profil: kafelki fixture'u mają ten sam `data-uia` bez identyfikatora (strażnik `fixture-guard.ts:179`), więc ring zawsze startuje na pierwszym.
- `history.back`, `location.assign` i nawigacja `nav-home` → `/browse`: zaślepki L2; w L3 klik `nav-home` liczy słuchacz strony i go anuluje.
- Karuzela kołowa Netflixa (przestawienie o cykl, `followTwin`, sklonowane karty, DW-94, DW-128): symulacja L2 (`focus-progress-row.test.ts:63-139`); zastępnik L3 daje tylko przesunięcie z przejściem.
- Fałszywe timery: w L3 termin `login` biegnie na zegarze wirtualnym, karuzela na prawdziwym przejściu.

**Szkic zegara strony (szczegóły należą do dev):**
```ts
export async function advancePageClock(run: EdgeRun, untilMs: number): Promise<number> {
  const now = (await run.cdp.evaluate('performance.now()')) as number;
  if (untilMs - now <= 0) throw new Error(`the page clock is at ${now} ms, past ${untilMs} ms`);
  const expired = nextEvent(run, 'Emulation.virtualTimeBudgetExpired', 15_000); // listener before the command
  await run.cdp.send('Emulation.setVirtualTimePolicy', { policy: 'advance', budget: Math.round(untilMs - now) });
  await expired;
  return (await run.cdp.evaluate('performance.now()')) as number;
}
```

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.9-dev-edge.vitest.json"` w `web/` -- expected: kod 0, wszystkie przypadki `passed`, 0 `skipped`; zapisać czas i liczbę testów.
- `node tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.9-dev-edge.vitest.json` -- expected: kod 0, `executed` ≥ 4 dla pięciu plików, brak `L3 FIXTURE-UNKNOWN`; liczby na plik do planu.
- `node --test tools/l3-mutation.test.mjs` -- expected: kod 0, 4 `pass`, 0 `fail`; zapisać czas.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.9` -- expected: `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`, `npm-test-edge`, `selftests`); jedyny pełny bieg `dotnet test`; zapisać czas kroku `npm-test-edge`, `selftests` i całej bramki, linie `RUNNER vitest-edge`, `RUNNER node`, `DOTNET`, `MAP`.
- Po bramce: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git diff --stat 45de57947e947228c7076939f317aee83de94910` -- expected: tylko pliki z AC 4.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.9-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-screens.ps1` (kroki 1, 2, 5, 8) i `tools/check-netflix-dpad.ps1` (kroki 3, 4, 5) na koncie: `not-applicable`, powód `live checks off`. Edge z oknem, konto Netflix, aplikacja: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` i w dziecku `l3-mutation.test.mjs` to L3/L4 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, commit `45de57947e947228c7076939f317aee83de94910`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.9-plan-npmci.log`); `npm run contracts` kod 0 (`4.9-plan-contracts.log`); `npm run build:page` kod 0 (`4.9-plan-probe-build.log`).
- Sondy (plik tymczasowy `web/page/edge/zz-probe-49.edge.test.ts`, usunięty, poza gitem): `npx vitest run --config vitest.edge.config.ts page/edge/zz-probe-49.edge.test.ts` trzy razy, kod 0 (`4.9-plan-probe-1.log`, `-2.log`, `-3.log`); wyniki w Design Notes.
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.9-plan-edge.vitest.json"`: kod 0, 11,7 s, 2 pliki, 22 testy `passed`; `l3-fixture-cases.mjs`: `browse.html` 4, `browse-progress-row.html` 1, pozostałe 0; `4.9-plan-test-1.log`. Brak czerwonych testów.
- (2) `node --test tools/l3-mutation.test.mjs`: kod 0, 3 `pass`, 13,7 s; `4.9-plan-test-2.log`. Brak czerwonych testów.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `45de57947e947228c7076939f317aee83de94910`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (arkusz, moduł kroków, plik przypadków, test L4, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, `node --test` i bramki, bez TBD.
- Trzy sondy w headless Edge na fixture'ach (plik tymczasowy, usunięty) potwierdziły przed planem: zegar wirtualny strony dla terminu `login` (ok. 60 ms ściany zamiast 10 s), ruch ringu na pięciu ekranach z proponowanymi regułami `layout.css`, zastępnik karuzeli z prawdziwym przejściem CSS, zmianę `profiles` → `browse` w jednym dokumencie i brak ringu na kopii bez kafelków. Błędu drivera nie znaleziono.
- W świeżym worktree brakowało ignorowanego `_bmad/custom/config.user.toml` (`tickets.py find 4.9`: „no active initiative”); `find` przeszedł z folderem epiki, a plik skopiowany z głównego checkoutu (poza gitem).
- Testy bazowe: `npm run test:edge` kod 0 (22 passed, 11,7 s), `node --test tools/l3-mutation.test.mjs` kod 0 (3 pass, 13,7 s); logi `4.9-plan-test-1.log`, `4.9-plan-test-2.log`. Kod produktu bez zmian.
- Braki tekstu AD (do `Open`): (1) AD-19 nie opisuje wirtualnego zegara strony (`Emulation.setVirtualTimePolicy`) jako sposobu na termin strony bez czekania na zegarze ściany (DW-463); (2) AD-19 mówi „inne `Runtime.evaluate` harnessu służą tylko do asercji na DOM”, a przypadki L3 (od 4.4) dają też bodźce w stronie: słuchacze, zastępnik karuzeli, podmiana `body`; (3) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a arkusz dostaje też `overflow` rzędu i `flex` siatki wyników (miejsce, nie ukrycie).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.
