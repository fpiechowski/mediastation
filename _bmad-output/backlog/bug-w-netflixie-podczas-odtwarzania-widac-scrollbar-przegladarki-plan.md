---
title: 'W Netflixie podczas odtwarzania widać scrollbar przeglądarki'
type: bugfix
ticket: 25
created: '2026-12-01'
status: ready-for-dev
baseline_revision: '43be5664e4e210da24f42d1b329e4857e6d97c57'
route: full
route_source: pinned
risk: low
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

## Plan Change Log

## Review Triage Log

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
- `/browse`, `/title`, `/search` wyglądają jak przed zmianą -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap plan zakończony na ALDER 2026-12-01 (`bmad-build-auto`, `Halt after planning.`). Kodu nie zmieniono, testów nie uruchomiono w tym etapie.
