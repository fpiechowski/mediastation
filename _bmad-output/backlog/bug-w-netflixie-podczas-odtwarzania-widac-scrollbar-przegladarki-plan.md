---
title: 'W Netflixie podczas odtwarzania widać scrollbar przeglądarki'
type: bugfix
ticket: 25
created: '2026-12-01'
status: built
baseline_revision: '43be5664e4e210da24f42d1b329e4857e6d97c57'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred:
  - summary: >-
      Nie pokazano, że scrollbar Netflixa na /watch należy do przewijania dokumentu (:root albo body), a nie do kontenera div.
    evidence: |-
      Reguła scrollbar-width: none działa na :root i body. Gdyby Netflix przewijał wewnątrz kontenera div, poprawka niczego by nie ukryła, a wszystkie testy (fałszywe arkusze w jsdom) dalej byłyby zielone. Rozstrzyga oględziny na żywo na /watch w Edge pod telewizorem (odbiór UM760) albo pomiar układu strony.
    location: >-
      web/page/drivers/netflix/watch-scrollbar.ts:6
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Na `/watch/<id>` Netflixa Edge pod telewizorem rysuje scrollbar dokumentu. W `web/` żadna reguła nie ukrywa scrollbara: runtime chowa tylko kursor (`web/page/runtime/idle-cursor.ts`).

**Approach:** Driver Netflixa dodaje jeden konstruowany arkusz `:root, body { scrollbar-width: none !important; }` do `document.adoptedStyleSheets`. Arkusz jest włączony tylko pod adresem `/watch` (ten sam test adresu co `passesRawKeys` i `holdsPause`). `onScreen` i `onTick` drivera synchronizują go z adresem. Przewijanie zostaje, znika tylko pasek.

## Boundaries & Constraints

**Always:**
- Reguła działa tylko pod adresem `/watch` (także z prefiksem języka, np. `/pl/watch/1`, i w czasie ładowania). Na `/browse`, `/title`, `/search` i pozostałych adresach arkusz nie istnieje albo ma `disabled = true`.
- Jeden arkusz na dokument. Synchronizacja dopisuje go na koniec `adoptedStyleSheets`, gdy jest włączony i go tam nie ma (strona może nadpisać listę). Nie usuwa i nie zmienia innych arkuszy (arkusze kursora z `idle-cursor.ts`, arkusze strony).
- Brak API (`CSSStyleSheet` brak, konstruktor rzuca, brak `replaceSync`, brak `adoptedStyleSheets`) nie rzuca z `onScreen` ani `onTick`: reszta tiku (pasek, panel, prompt, nakładka) działa dalej, a scrollbar zostaje widoczny.
- Komentarze i nazwy w kodzie po angielsku.

**Never:**
- Zmiana kontraktu `ServiceDriver`/`DriverApi` (`web/page/runtime/driver.ts`), runtime (`runtime.ts`, `screen.ts`, `idle-cursor.ts`), protokołu, C#, architektury i UX.
- `overflow: hidden` albo inna reguła, która zmienia przewijanie lub układ; nowy węzeł DOM (`<style>`); `::-webkit-scrollbar` jako jedyna reguła.
- Zmiana skrótów D-pad, ringu, ukrywania kursora; scrollbary innych usług i list wewnątrz paneli (`overflow-y: auto`).
- Uruchomienie aplikacji, Edge, live checków `tools/check-*` i czegokolwiek na koncie Netflix.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Odtwarzanie | fixture `watch.html` pod `/watch/1`, runtime z `netflixDriver`, tik minął | w `adoptedStyleSheets` jest włączony arkusz z `scrollbar-width: none` dla `:root` | brak |
| Pasek kontrolek | jak wyżej, potem `action` `down` | arkusz dalej włączony; `actionResult` i ring jak przed zmianą | brak |
| Ładowanie | `<body><p></p></body>` pod `/watch/1` | arkusz włączony (po adresie) | brak |
| Prefiks języka | `watch.html` pod `/pl/watch/1` | arkusz włączony | brak |
| Inne ekrany | fixture `browse.html` `/browse`, `title.html` `/title/1`, `search.html` `/search?q=x` | żaden włączony arkusz z `scrollbar-width` w `adoptedStyleSheets` | brak |
| Wyjście z `/watch` (SPA) | start na `/watch/1`, potem adres i DOM `/browse`, tik | ten sam arkusz ma `disabled = true`; powrót na `/watch/1` i tik włącza go znowu; nadal jeden taki arkusz | brak |
| Strona nadpisała listę | na `/watch/1` `adoptedStyleSheets = [foreign]`, tik | `[foreign, <arkusz scrollbara>]`, bez duplikatu | brak |
| Z kursorem w bezruchu | `pointer` brak w configu (`blocked`) na `/watch/1` | arkusze kursora i arkusz scrollbara są razem w liście | brak |
| Brak API | `CSSStyleSheet` undefined albo konstruktor rzuca, `/watch/1` | `screen` `watch` idzie, OK daje `trustedKey` `Space`, `onTick` nie rzuca | arkusz pominięty, scrollbar widoczny |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts` -- `netflixDriver`: `onScreen` (l. ~677), `onTick` (l. ~735), `passesRawKeys`/`holdsPause` (test adresu `WATCH_PATH.test(pathOf(location))`, l. ~814, ~856). `WATCH_PATH` (l. 62) i `pathOf` (l. 110) są prywatne: driver liczy wartość logiczną i podaje ją do nowego modułu. Nagłówek pliku (komentarz) opisuje zachowania drivera: dopisz jedno zdanie o arkuszu.
- `web/page/drivers/netflix/watch-dom.ts` -- wzorzec liścia: moduł z faktami `watch`, który nie importuje `driver.ts`. Nowy moduł ma taką samą zasadę.
- `web/page/runtime/idle-cursor.ts` -- wzorzec arkusza: `new win.CSSStyleSheet()`, `replaceSync`, `disabled`, dopisywanie brakujących do `adoptedStyleSheets`, `try/catch` na brak API. Nie zmieniaj tego pliku.
- `web/page/runtime/screen.ts` -- `TICK_MS` = 250, `SCREEN_CHECK_MS` = 100; tik woła `onTick` drivera zawsze, także przed rozpoznaniem ekranu.
- `web/page/drivers/netflix/watch-keys.test.ts` -- wzorzec testu: jsdom, cały runtime (`start`) z prawdziwym `netflixDriver` (`vi.resetModules()` + dynamiczny import), fixture'y `fixtures/*.html?raw`, `load(html, path)`, `testWindow()` (proxy na `window`), sprzątanie obserwatorów i nasłuchów w `afterEach`.
- `web/page/runtime/runtime.test.ts` (l. ~1335) -- wzorzec `FakeSheet` (`disabled`, `css`, `replaceSync`) i `sheetOn(rule)`.
- `web/page/drivers/netflix/check-title-walk.test.ts` (l. ~270) -- sonda live checku wyłącza tylko arkusze z `pointer-events: none`; nowy arkusz jej nie dotyczy. Nie zmieniaj.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/watch-scrollbar.test.ts` -- nowy plik testów (jsdom, harness jak w `watch-keys.test.ts`, `FakeSheet` na `window.CSSStyleSheet` i zapisywalne `document.adoptedStyleSheets`, przywrócone w `afterEach`) dla każdego wiersza macierzy I/O. Asercja główna ma komunikat, np. `expect(scrollbarHidden(), 'no enabled adopted sheet hides the document scrollbar on /watch').toBe(true)`. Test importuje tylko istniejące moduły (`runtime`, `screen`, `driver`), więc na starej logice pada asercją, nie błędem importu. Napisz go pierwszy i uruchom na niezmienionym kodzie -- dowód czerwieni (kryterium 2 biletu).
- [ ] `web/page/drivers/netflix/watch-scrollbar.ts` -- nowy liść: stała z regułą i funkcja `syncScrollbar(document, onWatch)`. Arkusz tworzy leniwie z `document.defaultView.CSSStyleSheet` przy pierwszym `onWatch = true`, ustawia `disabled = !onWatch` i dopisuje go, gdy jest włączony i go brak. Całość w `try/catch` (brak API = nic). Stan per dokument (`WeakMap<Document, …>` albo zmienna modułu: bundle działa raz na dokument).
- [ ] `web/page/drivers/netflix/driver.ts` -- na początku `onScreen` i `onTick` wołaj `syncScrollbar(document, WATCH_PATH.test(pathOf(document.location)))`, przed każdym `return`; dopisz zdanie w komentarzu nagłówka. Nic poza tym.

**Acceptance Criteria:**
- Given runtime z `netflixDriver` na `/watch/<id>`, when minie jeden tik (także przy pokazanym pasku kontrolek), then `document.adoptedStyleSheets` ma włączony arkusz, który ukrywa scrollbar dokumentu (`:root` z `scrollbar-width: none`), a dotychczasowe testy `watch*`, `focus*` i `runtime` przechodzą bez zmian.
- Given nowy plik testów na kodzie z `baseline_revision`, when biegnie `npx vitest run page/drivers/netflix/watch-scrollbar.test.ts`, then test pada asercją z komunikatem (nie błędem kompilacji ani importu), a po poprawce to samo polecenie kończy się kodem 0. Plan zapisuje nazwę czerwonego testu i komunikat.
- Given ekrany `/browse`, `/title`, `/search`, when runtime startuje i mija tik, then żaden włączony arkusz ze `scrollbar-width` nie jest w `adoptedStyleSheets` (wygląd bez zmian).
- Given `npm run contracts`, `npm run typecheck`, `npm test`, `npm run build:page` w `web/` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"` w katalogu głównym, when biegną raz po poprawce, then każde kończy się kodem 0.

## Implementation Notes

Dev na ALDER, 2026-12-01 (`bmad-build-auto`, `backlog-25 full`). Implementacja we własnej sesji, bez subagenta implementacji.

- `web/page/drivers/netflix/watch-scrollbar.test.ts` (nowy, 15 testów) napisany pierwszy i uruchomiony na niezmienionym kodzie: czerwony (patrz `## Verification`). Dla każdego wiersza macierzy I/O jest co najmniej jeden test; „Brak API” ma cztery (brak `CSSStyleSheet`, konstruktor rzuca, brak `replaceSync`, brak `adoptedStyleSheets`).
- `web/page/drivers/netflix/watch-scrollbar.ts` (nowy liść): `HIDE_SCROLLBAR` i `syncScrollbar(document, onWatch)`. Arkusz leniwie z `document.defaultView.CSSStyleSheet`, stan w `WeakMap<Document, CSSStyleSheet>`, całość w `try/catch`. Poza `/watch` funkcja nie tworzy arkusza, tylko wyłącza ten, który już jest.
- `web/page/drivers/netflix/driver.ts`: wywołanie `syncScrollbar(document, WATCH_PATH.test(pathOf(document.location)))` na początku `onScreen` i `onTick`; jedno zdanie w komentarzu nagłówka. Nic więcej.
- Decyzja (auto, 2026-12-01): test „idle cursor sheets and the scrollbar sheet live side by side” nie sprawdza łącznej liczby arkuszy (3), żeby nie wiązać się z liczbą arkuszy `idle-cursor.ts` (patch z przeglądu).
- Decyzja (auto, 2026-12-01): `HIDE_SCROLLBAR` zostaje dokładnie jak w planie (`:root, body { scrollbar-width: none !important; }`), bez rezerwy `::-webkit-scrollbar` (bilet: „jako jedyna reguła” zabronione, a Edge 121+ zna `scrollbar-width`).
- Zachowania, których nie zmieniono: skróty D-pad, ring, ukrywanie kursora, `idle-cursor.ts`, kontrakt `ServiceDriver`, C#.

## Plan Change Log

## Review Triage Log

### 2026-12-01 — Review pass
- verdicts: 20 findings — high 0, medium 0, low 11, false 8, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: brak rezerwy dla przeglądarki bez `scrollbar-width` (Edge < 121) — Edge pod telewizorem to bieżący stabilny Edge (znacznie nowszy niż 121); rezerwa `::-webkit-scrollbar` dodałaby drugą regułę i gałąź bez znanego przypadku.
  - `[maybe-false]` `[defer]` Blind: nie pokazano, że pasek Netflixa należy do przewijania dokumentu (`:root`/`body`), a nie do kontenera `div` — rozstrzyga oględziny na żywo na `/watch` (odbiór UM760) albo pomiar układu strony; w razie prawdy skutek `medium` (poprawka nic nie ukrywa). Wpis w `deferred`.
  - `[false]` `[reject]` Blind: testy nie sprawdzają, że prawdziwa przeglądarka ukrywa pasek — bilet wyłącza przebieg na żywo (Notes: „dowodem jest czerwony test jednostkowy”, live checks off); element zostaje w `## Verification` jako `not-applicable`.
  - `[low]` `[reject]` Blind: porażka stała (brak API) ponawiana w każdym tiku — tylko zbędna praca co 250 ms, Edge ma API, a bufor porażek to nowa gałąź i stan.
  - `[false]` `[reject]` Blind: wywołanie w `onScreen` zbędne — `screen.ts` wywołuje `onScreen` także po sprawdzeniu ekranu wyzwolonym mutacją, bez `onTick`; wywołanie skraca opóźnienie, a plan nakazuje oba miejsca.
  - `[false]` `[reject]` Blind: powielenie logiki arkusza z `idle-cursor.ts` — brak nazwanej szkody, a bilet zabrania zmiany `idle-cursor.ts`; wspólny pomocnik wymagałby zmiany tego pliku.
  - `[low]` `[reject]` Blind: brak testu, że wyłączony (poza `/watch`) arkusz nie wraca na listę po jej nadpisaniu — kod dopisuje arkusz tylko przy `onWatch`; nikt tego prędko nie zmieni, a test to dodatkowa praca bez znanego ryzyka.
  - `[false]` `[reject]` Blind: brak testu, że obce arkusze przeżywają pierwsze dopisanie — test „a page that replaced `adoptedStyleSheets`” zaczyna od listy `[foreign]` i oczekuje `[foreign, ours]`.
  - `[low]` `[reject]` Blind: test „control bar shown” łączy asercje o klawiszach i o arkuszu — to jest scenariusz z macierzy („pasek kontrolek: arkusz dalej włączony; `actionResult` jak przed zmianą”), nazwa go opisuje.
  - `[low]` `[patch]` Blind: `toHaveLength(3)` wiąże test z liczbą arkuszy `idle-cursor.ts` — usunięta ta asercja; zostają sprawdzenia po jednym arkuszu kursora i najechania oraz arkusza ukrywającego pasek.
  - `[low]` `[patch]` Blind: długa jednoliniowa dopiska w nagłówku `driver.ts` — zawinięta w dwie linie.
  - `[low]` `[patch]` Edge: komentarz „zostawia przewijanie i układ” jest zbyt mocny, bo `scrollbar-width: none` zabiera też rynnę paska — komentarz w `watch-scrollbar.ts` mówi teraz, że rynna znika z paskiem, a reguła `overflow` niczego nie zmienia.
  - `[false]` `[reject]` Edge: drugie wykonanie modułu w tym samym dokumencie tworzy drugi arkusz — cały runtime (`main.ts`) nie ma ochrony przed podwójnym wstrzyknięciem i uruchomiłby drugi runtime z własnymi nasłuchami; host wstrzykuje paczkę raz na dokument.
  - `[low]` `[reject]` Edge: porażka stała ponawiana w każdym tiku — to samo co wiersz 4.
  - `[false]` `[reject]` Edge: `disabled = false` ustawione przed dopisaniem do listy — arkusz poza `adoptedStyleSheets` nic nie robi, a następny tik dopisuje go znowu.
  - `[low]` `[reject]` Edge: Edge < 121 — to samo co wiersz 1.
  - `[low]` `[reject]` Edge: opóźnienie synchronizacji do 250 ms po zmianie adresu SPA — poprawka wymagałaby nowych haków (`pushState`/`popstate`) i powierzchni poza biletem; `onScreen` wywołuje synchronizację zaraz po zmianie ekranu.
  - `[false]` `[reject]` Intent-alignment: kryterium „brak paska” żyje na powierzchni prawdziwego okna Edge, a testy ćwiczą fałszywe arkusze w jsdom — bilet to przewiduje (live checks off, kryterium 2 wymaga testu jednostkowego); przebieg na żywo zostaje do odbioru na UM760.
  - `[false]` `[reject]` Intent-alignment: brak testu zmiany rozmiaru okna — reguła jest statyczna, a synchronizacja biegnie w każdym tiku niezależnie od rozmiaru.
  - `[low]` `[reject]` Intent-alignment: testy „inne ekrany” przechodzą też bez żadnego arkusza — chronią przed późniejszą globalną regułą; kryterium 3 da się pokazać tylko negatywnie, a wiersz „Wyjście z `/watch`” dowodzi wyłączenia po opuszczeniu.

## Design Notes

Decyzje (2026-12-01 (auto), plan na ALDER):
- Miejsce poprawki: driver Netflixa, nie runtime i nie start Edge. Powód: runtime nie zna nazw ekranów ani adresów usług (AD-6, `screen.ts`), a nowa metoda w `ServiceDriver` to zmiana kontraktu z AD-6. Flaga Edge (`--hide-scrollbars`) działa we wszystkich usługach i ekranach, więc łamie kryterium 3.
- Kryterium: adres `/watch`, nie ekran `watch`. Powód: scrollbar jest też w czasie ładowania i na `/watch` z `error`/`limit`; ten sam test adresu mają `passesRawKeys` i `holdsPause`.
- Reguła `scrollbar-width: none` na `:root` i `body`. Powód: w Chromium (Edge 121+) ta właściwość na elemencie głównym ukrywa scrollbar okna, a przewijanie i układ zostają; `body` obejmuje stronę, gdzie to `body` jest kontenerem przewijania. `overflow: hidden` zmieniłoby zachowanie strony.
- Kryterium 4 biletu (zmiana niepotrzebna) nie ma zastosowania: kod nie ma reguły, a reprodukcji na żywo nie ma (live checks off).

Kształt modułu (przykład, nie wiążący):

```ts
const HIDE_SCROLLBAR = ':root, body { scrollbar-width: none !important; }';
export function syncScrollbar(document: Document, onWatch: boolean): void {
  try {
    // create lazily on first onWatch, then: sheet.disabled = !onWatch;
    // if (!sheet.disabled && !document.adoptedStyleSheets.includes(sheet)) append it
  } catch { /* no API: the scrollbar stays */ }
}
```

## Verification

Maszyna: ALDER (`ALDER`, płyta `B760 Pro RS/D4`), stan z 2026-12-01. Dev zapisuje maszynę, polecenie, kod wyjścia i commit każdego przebiegu. Pełny wynik każdego przebiegu `npm test` i `dotnet test` idzie do `%TEMP%\mediastation-briefs\backlog-25-dev-test-<k>.log` (`<k>` liczy przebiegi); plan zapisuje ścieżkę i nazwę każdego czerwonego testu.

**Commands:**
- `cd web; npm ci` -- expected: exit 0 (worktree nie ma `node_modules`).
- `cd web; npx vitest run page/drivers/netflix/watch-scrollbar.test.ts` na kodzie bez poprawki -- expected: exit 1, test pada asercją z komunikatem; zapisz nazwę testu i komunikat.
- `cd web; npm run contracts` -- expected: exit 0 (eksport schematów przez `dotnet test --filter Category=SchemaExport`, potem generowanie).
- `cd web; npm run typecheck` -- expected: exit 0.
- `cd web; npm test` -- expected: exit 0, nowy plik zielony, reszta bez zmian.
- `cd web; npm run build:page` -- expected: exit 0, bundle się buduje.
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` -- expected: exit 0, bez zmian w testach .NET.

**Live (not-applicable: live checks off):**
- Na `/watch/<id>` w Edge pod telewizorem prawa krawędź okna nie ma scrollbara, także przy pokazanym pasku kontrolek i po zmianie rozmiaru okna -- `not-applicable`, powód `live checks off` (best-effort na bieżącej maszynie i część odbioru na UM760).
- `/browse`, `/title`, `/search` wyglądają jak przed zmianą -- `not-applicable`, powód `live checks off` (także `verification stage off`).

**Wynik przebiegów (dev, ALDER, płyta `B760 Pro RS/D4`, 2026-12-01).** Logi w `%TEMP%\mediastation-briefs\`. „Commit” to HEAD, na którym biegło polecenie; przebiegi 1–5 szły na drzewie roboczym nad `591a3a9` (baza etapu plan) bez commitu kodu, przebiegi 6–8 na `3bd0bb3` (commit kodu, po patchach z przeglądu).

| # | Polecenie | Kod | Commit | Wynik / log |
|---|-----------|-----|--------|-------------|
| 1 | `cd web; npm ci` | 0 | `591a3a9` | `backlog-25-npmci.log` (ostrzeżenie `esbuild` postinstall zablokowany: bez wpływu) |
| 2 | `cd web; npx vitest run page/drivers/netflix/watch-scrollbar.test.ts` **bez poprawki** (tylko nowy test) | 1 | `591a3a9` + nowy plik testu | 8 czerwonych, 7 zielonych z 15; `backlog-25-dev-red.log` |
| 3 | `cd web; npm run contracts` | 0 | `591a3a9` + zmiany | `backlog-25-dev-contracts.log` |
| 4 | `cd web; npm run typecheck` | 0 | `591a3a9` + zmiany | `backlog-25-dev-typecheck.log` |
| 5 | `cd web; npm test` (przebieg 1) | 0 | `591a3a9` + zmiany | 61 plików, 2424 testy zielone; `backlog-25-dev-test-1.log` |
| 5b | `cd web; npm run build:page` | 0 | `591a3a9` + zmiany | `backlog-25-dev-build-page.log` |
| 5c | `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (przebieg 2) | 0 | `591a3a9` + zmiany | „Test run summary: Passed!”, failed 0; `backlog-25-dev-test-2.log`; w patchach z przeglądu nie ma zmian w C# |
| 6 | `cd web; npm run typecheck` (po patchach) | 0 | `3bd0bb3` | `backlog-25-dev-typecheck-2.log` |
| 7 | `cd web; npm test` (przebieg 3, po patchach) | 0 | `3bd0bb3` | 61 plików, 2424 testy zielone, nowy plik zielony (15); `backlog-25-dev-test-3.log` |
| 8 | `cd web; npm run build:page` (po patchach) | 0 | `3bd0bb3` | `backlog-25-dev-build-page-2.log` |

Czerwone testy z przebiegu 2 (bez poprawki), każdy pada asercją z komunikatem (`AssertionError`), nie błędem importu ani kompilacji:
- `document scrollbar on /watch > playback: an enabled sheet hides the scrollbar of the document` — „no enabled adopted sheet hides the document scrollbar on /watch: expected false to be true”.
- `… > control bar shown: the sheet stays and the key still goes the same way` — „the scrollbar sheet is gone after the control bar is shown”.
- `… > loading (no screen yet): the address alone enables the sheet` — „no enabled adopted sheet hides the document scrollbar while /watch loads”.
- `… > language prefix: /pl/watch/1 is /watch` — „no enabled adopted sheet hides the document scrollbar on /pl/watch”.
- `… > the rule hides the bar only: no overflow rule and no node for it` — „the scrollbar sheet was never built”.
- `leaving and entering /watch in the same document > disables the sheet on /browse and enables the same one again on /watch` — „expected false to be true” (asercja bez komunikatu w tym przebiegu; komunikat dodany po nim).
- `sheet list > a page that replaced adoptedStyleSheets gets the sheet appended once, behind its own` — „the sheet list is not [foreign, scrollbar sheet] after the page replaced it”.
- `sheet list > idle cursor sheets and the scrollbar sheet live side by side` — „the scrollbar sheet is missing next to the idle cursor sheets”.

Po poprawce (przebieg 7) żaden test nie jest czerwony. Pełny test .NET (przebieg 2) bez czerwonych testów.

Audyt macierzy I/O (wiersz → test, wszystkie uruchomione i zielone w przebiegu 7): Odtwarzanie → `playback`; Pasek kontrolek → `control bar shown`; Ładowanie → `loading`; Prefiks języka → `language prefix`; Inne ekrany → `other screens` (`browse`, `title`, `search`); Wyjście z `/watch` (SPA) → `leaving and entering /watch`; Strona nadpisała listę → `a page that replaced adoptedStyleSheets`; Z kursorem w bezruchu → `idle cursor sheets and the scrollbar sheet live side by side`; Brak API → cztery testy `a window without the API`.

## Auto Run Result

Status: built. Dev na ALDER 2026-12-01 (`bmad-build-auto`, `backlog-25 full`).

**Zmiana.** Driver Netflixa trzyma jeden konstruowany arkusz `:root, body { scrollbar-width: none !important; }`: włączony i dopisany do `document.adoptedStyleSheets` pod adresem `/watch` (także z prefiksem języka i w czasie ładowania), wyłączony pod każdym innym. Strona może nadpisać listę arkuszy, więc włączony arkusz wraca na jej koniec. Brak API nie rzuca, a scrollbar zostaje.

**Pliki.**
- `web/page/drivers/netflix/watch-scrollbar.ts` (nowy): arkusz i `syncScrollbar`.
- `web/page/drivers/netflix/watch-scrollbar.test.ts` (nowy): 15 testów, każdy wiersz macierzy I/O; na kodzie bazowym 8 czerwonych z komunikatem.
- `web/page/drivers/netflix/driver.ts`: dwa wywołania `syncScrollbar` i zdanie w nagłówku.
- Commit kodu `3bd0bb3597df49a360e58ddd8e4d3b3eca939cd5`.

**Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 20 ustaleń: patche 3 (wszystkie `low`: asercja liczby arkuszy, zawinięcie linii nagłówka, treść komentarza o rynnie paska), odroczone 1 (`maybe-false`, `medium (unverified)`: czy pasek należy do przewijania dokumentu), odrzucone 16 z powodami w `## Review Triage Log` (8 `low`, 8 `false`; verification-gap: bez ustaleń). Zalecenie przeglądu następczego: `false` (zaczęto patche tylko `low`).

**Weryfikacja.** Patrz `## Verification`: `npm ci`, `contracts`, `typecheck`, `npm test` (2424 zielone), `build:page`, `dotnet test --filter "Category!=Desktop"` (zielone), wszystkie z kodem 0 po poprawce; czerwony przebieg bez poprawki zapisany z nazwami testów. Pozycje na żywo: `not-applicable`, powód `live checks off` (`verification stage off`).

**Ryzyka resztkowe.**
- Reguła nie była widziana w prawdziwym Edge (live checks off). Jeśli scrollbar Netflixa należy do kontenera `div`, a nie do dokumentu, reguła niczego nie ukryje (wpis w `deferred`); rozstrzyga odbiór na UM760 (best-effort: prawa krawędź okna `/watch`, pasek kontrolek pokazany, zmiana rozmiaru okna; `/browse`, `/title`, `/search` bez zmian).
- Edge starszy niż 121 nie zna `scrollbar-width`; pod telewizorem jest bieżący Edge, więc to teoretyczne.
- `scrollbar-width: none` zabiera też rynnę paska: układ `/watch` może zyskać szerokość paska (to zamierzony skutek ukrycia).
