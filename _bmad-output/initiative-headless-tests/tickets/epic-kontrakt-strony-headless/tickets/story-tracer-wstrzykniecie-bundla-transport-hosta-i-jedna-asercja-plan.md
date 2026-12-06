---
title: "Tracer: wstrzyknięcie bundla, transport hosta i jedna asercja na fixture'ze Netflixa"
type: feature
ticket: '4'
created: '2026-12-06'
status: built
baseline_revision: 'ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7'
route: full
route_source: pinned
risk: high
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

**Problem:** Harness L3 (4.3) startuje Edge i podaje fixture przez `Fetch`, ale nie wstrzykuje bundla strony, nie ma bindingu, transportu hosta ani obsługi `trustedKey`. Fixture bez arkusza układu ma karty o szerokości 0, a lista plików fixture'ów (`screens.json`) nie istnieje. Bez tego żaden przypadek L3 nie sprawdza drivera (R9, AD-19).

**Approach:** Harness wstrzykuje `web/page/dist/runtime.js` jak host (`BuildInitScript`, binding `__msBridge` po każdej nawigacji głównej ramki), wysyła koperty wyrażeniem z `web/contracts/host/host-literals.json`, odpowiada na `trustedKey` tylko klawiszami z `trustedPageKeys` i podaje `fixtures/layout.css` przez `Fetch` z doklejonym `<link>`. Nowy `fixtures/screens.json` (19 wpisów) i jeden przypadek tracera: koperta `action` na `browse` daje ekran `browse` i ring na widocznej karcie; bez arkusza ten sam przypadek jest czerwony.

## Boundaries & Constraints

**Always:**
- Kolejność jak w hoście (`BrowserHost.Cdp.cs:108-113`): po bramie `Fetch.enable` harness wysyła `Runtime.addBinding { name: '__msBridge' }`, potem `Page.enable`. `openFixture` przed `Page.navigate` rejestruje skrypt `Page.addScriptToEvaluateOnNewDocument { source }` (bez `worldName`, bez `runImmediately`); poprzedni skrypt tego biegu najpierw usuwa (`Page.removeScriptToEvaluateOnNewDocument`). Na każde `Page.frameNavigated` bez `sessionId` i bez `frame.parentId` harness wysyła znowu `Runtime.addBinding` (wywołanie śledzone, błąd na liście `errors`).
- Skrypt = `(function (__msPageConfig) {\n<runtime.js>\n})(<config>);`, config `JSON.stringify` z kluczami w kolejności `binding`, `deliverEvent`, `service`, `driverVersion`, `pointer`: `__msBridge`, `__msDeliver`, nazwa drivera (`netflix`), `driverVersion` z `manifest.json` drivera, `blocked`. Bundle czytany z `web/page/dist/runtime.js` (buduje go `npm run build:page` w `test:edge`); brak pliku to wyjątek z nazwą ścieżki i poleceniem `npm run build:page`.
- Transport: `deliver(envelope)` = jedno `Runtime.evaluate { expression: deliver.prefix + JSON.stringify(JSON.stringify(envelope)) + deliver.suffix, returnByValue: true, silent: true }` z limitem; zwraca `result.value`. `prefix`, `suffix` i `trustedPageKeys` pochodzą tylko z `host-literals.json`; brak pliku to wyjątek przed startem Edge z poleceniem `npm run contracts`. Klient `Cdp` dostaje `{ trustedKeys: Object.keys(trustedPageKeys) }`.
- `Runtime.bindingCalled` z `name === '__msBridge'` i bez `sessionId`: `payload` po `JSON.parse` idzie na listę `messages`; błąd parsowania idzie na `errors`. Wiadomość `trustedKey` z kluczem, dla którego `Object.hasOwn(trustedPageKeys, key)`, daje dwa `Input.dispatchKeyEvent` jeden po drugim: `keyDown`, potem `keyUp`, parametry dokładnie z pliku. Inny klucz trafia na listę `rejectedKeys` i nie daje żadnego `Input.*`. Rejestr odrzucenia i wysyłki powstaje synchronicznie w słuchaczu, przed wysyłką.
- Arkusz: `openFixture` dokleja `<link rel="stylesheet" href="<origin fixture'u>/__ms-l3/layout.css">` przed pierwszym `<body` (bez wielkości liter), a bez `<body` na początek treści. Żądanie `Stylesheet` bez `sessionId` dokładnie pod tym adresem dostaje `Fetch.fulfillRequest` (`text/css; charset=utf-8`) z pliku `layout.css` katalogu fixture'ów; gdy pliku nie ma, dostaje `fail` jak każde inne. Katalog fixture'ów: opcja `fixturesDir`, domyślnie `web/page/drivers/<driver>/fixtures`.
- `Runtime.evaluate` w `harness.ts` jest tylko w `deliver` (i w istniejącym `cdp.evaluate` klienta). Asercje DOM robi test przez `run.cdp.evaluate`.
- Każde czekanie na zdarzenie albo stan z limitem (DW-463): `waitMessage` budzi się na wiadomość, nie na zegar.
- `layout.css` daje tylko rozmiar i miejsce: bez `url(`, `@import`, `//`, `display: none` i `visibility`. `sanitize-fixture.mjs` bez zmian.
- Pliki `*.edge.test.ts` i `harness.ts` zostają poza `tsc`; bez `import.meta.env` i `process.env.NODE_ENV` (także w komentarzu); bez nowej zależności npm.

**Never:**
- Własna kopia wyrażenia `deliver`, nazw lub parametrów zaufanych klawiszy w `harness.ts`. Zmiana `tools/cdp.mjs` (reguła klawiszy po `params.code` zostaje).
- Przypadki dla innych ekranów (tickety 9–11, 16), krok bramki `npm-test-edge`, `ci.yml`, inwentarz `vitest-edge` (ticket 8), `tools/coverage-map.json` (ticket 14), wpis DW-410, `MS_FIXTURE_DIR` (sonda dryfu, AD-23).
- `src/` (C#), `tools/run-gates.ps1`, `tools/MediaStation.Checks.psm1`, `tools/check-checks-module.ps1` (ticket 4.6), pliki HTML fixture'ów, `sanitize-fixture.mjs`, `manifest.json`.
- Asercja tytułów, liczby kart, `navigator.webdriver` (w headless Edge `true`, AD-19 „Czego L3 nie sprawdza”).
- `it.skip`, `skipIf`, `ctx.skip()`; Edge z oknem, konto Netflix, `tools/check-*`, aplikacja.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tracer na `browse` | `openFixture({ driver: 'netflix' })` (`browse.html`, arkusz z repo), potem `sendAction('right')` | `hello` i `screen` `{ name: <screen wpisu browse.html z screens.json> = 'browse' }`; `deliver` zwraca `handled`; `actionResult` z tym samym `id`; dokładnie jeden element z ringiem (inline `box-shadow` niepusty), pasuje do `[data-uia^="carousel-row-section"] a[data-uia$="-card"]`, `width > 0`, `height > 0`, `left >= 0`, `right <= innerWidth`, `visibility` różne od `hidden`; żądanie `…/__ms-l3/layout.css` `Stylesheet` ma `fulfill`; `errors` puste | brak |
| Bez arkusza | kopia `fixtures/` bez `layout.css` w folderze tymczasowym, `fixturesDir` na nią, ten sam przypadek | `screen` `browse`, `deliver` `handled`, ale predykat ringu z wiersza wyżej daje `false` (karty mają szerokość 0, ring trafia poza kartę; sonda planu: przycisk wyszukiwania 16×6); żądanie arkusza ma `fail` | test oczekuje `false` |
| `trustedKey` spoza listy | strona woła binding z `trustedKey` `Backspace`, potem `constructor` | `rejectedKeys` = `['Backspace', 'constructor']`; brak wpisu w `dispatchedKeys`; strona nie dostaje `keydown`; `errors` puste | brak |
| `trustedKey` z listy | potem `trustedKey` `Space` | `dispatchedKeys` = `[keyDown, keyUp]` równe `trustedPageKeys.Space`; strona dostaje `keydown` z `code === 'Space'` | błąd wysyłki na `errors` |
| Brak `host-literals.json` / `runtime.js` | plik nie istnieje | wyjątek z nazwą pliku i poleceniem (`npm run contracts`, `npm run build:page`) | FAIL, nie pominięcie |
| `screens.json` | lista i pliki HTML `fixtures/` | 19 wpisów; każdy plik ma wpis, każdy wpis ma plik; `screen` z enum `page-screen`; `probe` boolean; bez duplikatów i innych pól | przypadki ujemne: brak wpisu, wpis bez pliku, duplikat, zły `screen`, `probe` nie boolean, dodatkowe pole, nie tablica → niepusta lista problemów |

</intent-contract>

## Code Map

- `web/page/edge/harness.ts` (4.3, 460 linii) -- `launchEdge`: brama `Fetch.enable` (l. 378), `Target.*`, `Page.enable` (l. 382), `Browser.getVersion`; słuchacz `Fetch.requestPaused` (l. 324-340, dziś `fulfill` tylko dla `Document` fixture'u, `Content-Type` html); `track`/`settle` (l. 196-213) dla wywołań bez czekania; `openFixture` (l. 387-422: czyta `manifest.json` i plik z `DRIVERS_DIR/<driver>/fixtures`, czeka `Page.loadEventFired`, potem `settle`); `Cdp.open(..., 'fixture', {}, …)` (l. 321) -- tu `{ trustedKeys }`. `EdgeRun` (l. 62-84) dostaje: `messages`, `waitMessage(predicate, timeoutMs?)`, `deliver(envelope)`, `sendAction(key, repeat?)` (koperta `{ v: 1, type: 'action', id: 'l3-a<n>', payload: { key, repeat } }`, zwraca `{ id, result }`), `dispatchedKeys`, `rejectedKeys`, `settle()`. `OpenFixtureOptions` dostaje `fixturesDir`. Eksport stałych `BINDING_NAME`, `DELIVER_EVENT` i funkcji `buildInitScript(runtimeSource, { service, driverVersion })`.
- `web/page/edge/harness.edge.test.ts` (4.3, 8 testów) -- przypadek (a) l. 48-50 oczekuje jednego `fulfill`; po zmianie są dwa (dokument i arkusz). Tu też nowy `describe` źródeł harnessu (bez Edge).
- `tools/cdp.mjs` -- tryb `fixture`: po bramie przechodzą `Runtime.*` poza `Runtime.enable`, `Page.*`, `Input.dispatchKeyEvent` tylko z `params.code` w `trustedKeys` (l. 136). Bez zmian; tylko do odczytu.
- `web/contracts/host/host-literals.json` -- poza git (`.gitignore:7`), pisze go `npm run contracts` (`SchemaExportTests.cs:55-59`); typy `web/contracts/host-literals.d.ts` (`HostLiterals`, `DispatchKeyParams`).
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:198,208-224` -- `PageConfigParameter`, `BuildInitScript` (wzór dla `buildInitScript`); `src/MediaStation.Core/Contracts/PageMessages.cs:17` -- `BindingName = "__msBridge"`; `BrowserHost.PageMessages.cs:26-53` -- ponowny `Runtime.addBinding` na `Page.frameNavigated` głównej ramki; `BrowserHost.TrustedKeys.cs:70-72` -- `keyDown` i `keyUp` jeden po drugim. Golden C#: `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs:35-38`. Tylko do odczytu.
- `web/page/runtime/` -- `bridge.ts:56,70-84` (strona woła `window[binding](JSON.stringify(koperta))`), `runtime.ts:101-103,146-181,247` (`trustedKey { key }`, `actionResult { target }`, `hello`), `screen.ts:59` (`screen` przy zmianie), `focus.ts:11,131-141,168-172` (ring = inline `box-shadow`, `isInView`). `bundle.test.ts:29-31`, `bundle.dom.test.ts:43-55` -- istniejące kopie wrappera (zostają).
- `web/page/drivers/netflix/driver.ts:555-573` (`recognizeScreen`), `:575-586` (`onAction`: pierwszy klawisz stawia ring); selektory kart i rzędów `:35-60`.
- `web/page/drivers/netflix/fixtures/` -- 19 plików HTML, bez `<head>`, bez stylów; `browse.html` ma `nav`, rzędy `carousel-row-section-*` z `carousel-scroller`, karty `progress-card`/`*-card`, przyciski `carousel-hawkins-*`.
- `web/page/drivers/netflix/fixture-guard.test.ts:11-18,33-35,45-50` -- dziś każdy plik w `fixtures/` musi być `.html` i mieć znacznik w pierwszej linii: `layout.css` i `screens.json` by go złamały.
- `web/contracts/schema/page-screen.schema.json` -- `properties.name.enum`: `profiles, browse, modal, title, search, watch, limit, error` (po `npm run contracts`).
- `web/tsconfig.json` -- `exclude` ma testy z API Node (`fixture-guard.test.ts` itd.) i `page/edge`; nowy test z `node:fs` dochodzi tu.
- `tools/netflix-dump-screens.mjs:26-38,67-75` -- ekrany zrzutu: bramka profili, `browse`, `modal`, `/title/<jbv>`, `/search?q=a`, `/watch/1`, wylogowanie; podstawa `probe`.
- Nie zmieniać: `src/`, `tools/`, `web/page/runtime/`, `web/page/drivers/netflix/*.ts`, pliki HTML fixture'ów, `web/vitest*.config.ts`, `web/package.json`.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/fixtures/layout.css` -- nowy arkusz (komentarz bez `//`: AD-19, harness podaje go przez `Fetch`, tylko rozmiar i miejsce): stałe rozmiary i układ dla nagłówka (`nav[data-uia="navigation"]`, `a[data-uia^="nav-"]`, ikona i pole wyszukiwania), rzędów (`[data-uia^="carousel-row-section"]`, `[data-uia="carousel-scroller"]` jako `flex`), kart (`a[data-uia$="-card"]`, 240×135, `flex: none`), przycisków (`button`, `[role="button"]`, `[data-uia^="carousel-hawkins-"]`) i pól (`input`); pierwsza karta rzędu mieści się w oknie 756 px. Wzór w Design Notes. -- verify (1), (2).
- [x] `web/page/drivers/netflix/fixtures/screens.json` -- tablica 19 obiektów `{ "file", "screen", "probe" }` w porządku nazw plików, wartości z tabeli w Design Notes. -- verify (3).
- [x] `web/page/drivers/screens-list.ts` -- czysta funkcja `screensListProblems(list: unknown, htmlFiles: readonly string[], screenNames: readonly string[]): string[]` (reguły z wiersza `screens.json` macierzy), komentarz AD-19. -- verify (3).
- [x] `web/page/drivers/netflix/screens-json.test.ts` -- czyta `fixtures/screens.json`, listę `*.html` z `fixtures/` (`node:fs`) i enum z `contracts/schema/page-screen.schema.json`; asercje: lista problemów pusta, 19 wpisów = liczba plików HTML; przypadki ujemne z macierzy na kopiach listy. -- verify (3).
- [x] `web/page/drivers/netflix/fixture-guard.test.ts` -- pliki `layout.css` i `screens.json` leżące bezpośrednio w folderze `fixtures` wychodzą z listy plików HTML (zamknięta lista dwóch nazw, AD-19); nowy przypadek: każdy `layout.css` pod `drivers/*/fixtures/` nie ma `url(`, `@import` ani `//`. Pozostałe reguły bez zmian. -- strażnik zostaje zielony i dalej łapie inny plik w `fixtures/`.
- [x] `web/tsconfig.json` -- `exclude` dostaje `page/drivers/netflix/screens-json.test.ts`. -- `typecheck` bez `@types/node`.
- [x] `web/page/edge/harness.ts` -- zmiany z Always i Code Map: odczyt `host-literals.json` i `runtime.js` (ścieżki przez `new URL(..., import.meta.url)`), `trustedKeys` klienta, binding i jego ponowienie, `buildInitScript`, rejestr skryptu w `openFixture`, `fixturesDir`, `<link>` i `fulfill` arkusza, `messages`/`waitMessage`, `deliver`/`sendAction`, `trustedKey` z `dispatchedKeys`/`rejectedKeys`, `settle` w `EdgeRun`; komentarz nagłówka: wstrzyknięcie i transport jak w hoście (AD-7, AD-19), skąd literały. -- verify (1), (4).
- [x] `web/page/edge/harness.edge.test.ts` -- (a) przypadek fixture'u: dwa `fulfill` (dokument `Document` i arkusz `Stylesheet` `https://www.netflix.com/__ms-l3/layout.css`), reszta asercji bez zmian; (b) nowy `describe` źródeł (bez Edge): tekst `harness.ts` nie zawiera `deliver.prefix`, `deliver.suffix`, `dispatchEvent(`, `windowsVirtualKeyCode`, `nativeVirtualKeyCode` ani żadnej nazwy z `trustedPageKeys` w cudzysłowie `'`, `"` lub `` ` ``; `deliver.suffix` zawiera `'${DELIVER_EVENT}'`; `BrowserLaunch.cs` zawiera `PageConfigParameter = "__msPageConfig"`, linię szablonu `$"(function ({PageConfigParameter}) {{\n{runtimeSource}\n}})({config});"` i klucze configu w kolejności `["binding"]`, `["deliverEvent"]`, `["service"]`, `["driverVersion"]`, `["pointer"]`; `PageMessages.cs` ma `BindingName = "${BINDING_NAME}"`; `buildInitScript('// banner\n(() => { go(__msPageConfig); })();\n', { service: 'netflix', driverVersion: '0.0.0' })` równa się golden z `BrowserHostTests.Launch.cs:38`. -- verify (1).
- [x] `web/page/edge/netflix.edge.test.ts` -- nowy plik, `close()` w `afterEach`, katalog tymczasowy usuwany: wspólna funkcja `observeBrowseRing(run, fixturesDir?)` (otwiera `browse.html`, czeka `screen`, `sendAction('right')`, czeka `actionResult` z `id`, zwraca ekran, wynik `deliver`, `target`, opis elementu z ringiem i wynik predykatu); przypadki macierzy: tracer, bez arkusza (`cpSync` katalogu fixture'ów bez `layout.css`), `trustedKey` (bodziec: `run.cdp.evaluate` woła `window.__msBridge(...)` jak strona; nasłuch `keydown` w stronie zapisuje `code`; czekanie przez `waitMessage` i `settle`). -- verify (1), (2), (4).

**Acceptance Criteria:**
- Given ALDER z Edge 158, `npm ci`, `npm run contracts`, when w `web/` biegnie `npm run test:edge`, then kod 0, każdy test `passed`, 0 `skipped`/`todo`, wynik ma przypadek tracera na `browse` (ekran `browse`, ring na widocznej karcie), przypadek bez arkusza i przypadek `trustedKey`, a po biegu żaden `msedge.exe` z `ms-l3-edge-` w linii poleceń nie żyje.
- Given gałąź z całą zmianą, when biegnie `git grep -nF -e "const d={json:" -e "dispatchEvent(" -e "windowsVirtualKeyCode" -- web/page/edge/harness.ts`, then brak trafień.
- Given gałąź z całą zmianą, when biegną `npm test` i `npm run typecheck` w `web/` (po `npm run contracts`), then oba kod 0; `screens-json.test.ts` i `fixture-guard.test.ts` przechodzą, a `npm test` nie wymienia pliku `*.edge.test.ts`.
- Given gałąź z całą zmianą, when biegnie `dotnet test --filter "Category!=Desktop"` (w bramce), then 0 failed.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.4`, then ostatnia linia `GATE PASS`.

## Implementation Notes

- Dev (2026-12-06, ALDER, baza `ba3f8fc`, `bmad-build-auto` route `full`, implementacja w tej sesji). Pliki: `web/page/edge/harness.ts` (binding, wstrzyknięcie, transport `deliver`/`sendAction`, `trustedKey`, arkusz, `messages`/`waitMessage`/`settle`), `harness.edge.test.ts` (dwa `fulfill`, `describe` źródeł, brak plików), nowy `netflix.edge.test.ts` (tracer, bez arkusza, drugi fixture w biegu, `trustedKey`), `fixtures/layout.css`, `fixtures/screens.json` (19 wpisów), `drivers/screens-list.ts`, `netflix/screens-json.test.ts`, `fixture-guard.test.ts` (wyjątek dwóch nazw, strażnik arkusza), `tsconfig.json` (`exclude`).
- Odkrycie (bodziec `trustedKey`): runtime połyka klawisze nawigacji na `body` (`page/runtime/raw-keys.ts`, `stopImmediatePropagation` w capture na `window`) i przepuszcza je nad polem tekstowym. Strona nie dostaje więc `keydown` ze `Space` na `body`. Test daje fokus polu szukania (`input`) i tam obserwuje `keydown` i `keyup` z `code === 'Space'`. Headless Edge dostarczył klawisz bez `Emulation.setFocusEmulationEnabled` (sprawdzone sondą, plik usunięty), więc harness tego nie wysyła. Wiersz macierzy „strona dostaje `keydown`” jest spełniony w tej postaci (decyzja 2026-12-06 (auto), dev).
- `harness.ts` nie zawiera tekstów `deliver.prefix`/`deliver.suffix` (destrukturyzacja `prefix`/`suffix`), bo test źródeł szuka ich w pliku. `buildInitScript` bierze `service` i `driverVersion` z `manifest.json` drivera.
- Różnica AD-19 i drzewa: AD-19 podaje `web/contracts/host/host-literals.json`; drzewo ma ten folder (`web/contracts/host/`, poza git, pisze go `npm run contracts`), więc ścieżka jest zgodna. Brak różnicy do zgłoszenia.
- Nowe wpisy DW: brak.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 27 rows (findings of the four lenses with the same claim are one row) — high 0, medium 0, low 23, false 4, maybe-false 0
- findings (lensy: blind-hunter BH, edge-case-hunter EC, verification-gap VG, intent-alignment IA); 7 patched, 20 rejected:
  - `[low]` `[patch]` VG: `keyUp` nie jest obserwowany po stronie strony — dodany nasłuch `keyup` i asercja `['Space']` w `netflix.edge.test.ts`.
  - `[low]` `[patch]` VG: drugi `openFixture` w biegu nietestowany — dodany przypadek: dwa fixture'y, `deliver` daje `handled` (podwójny runtime dałby `duplicate`), jedna `actionResult`.
  - `[low]` `[patch]` EC: `null` jako payload bindingu trafia na `messages` — teraz idzie na `errors`, a `messages` zawiera tylko obiekty.
  - `[low]` `[patch]` BH: nagłówek `layout.css` obiecuje więcej, niż sprawdza strażnik — komentarz opisuje to, co strażnik odrzuca.
  - `[low]` `[patch]` BH, EC: tytuł testu „co najmniej jeden fixture z `probe`” przesadza — przemianowany na „marks `browse.html`”.
  - `[low]` `[patch]` BH: dodatki w `fixture-guard.test.ts` po polsku, a kod i komentarze mają być po angielsku — przetłumaczone.
  - `[low]` `[patch]` IA: `driverVersion: '0.0.0'` wpisany na sztywno w teście tracera — czytany z `manifest.json`.
  - `[low]` `[reject]` VG: testy „źródła zgodne z hostem” i czyste funkcje biegną tylko w `npm run test:edge`, żadna bramka tego nie uruchamia — ticket mówi „nie dodaje kroku bramki (ticket 8)” i dopuszcza „test harnessu”; przeniesienie do `npm test` wymaga `server.fs.allow` w `vitest.config.ts` (poza zakresem planu). Krok `npm-test-edge` dodaje ticket 8.
  - `[low]` `[reject]` BH, EC: `waitMessage` zwraca stare wiadomości po drugim `openFixture`, `messages` nie jest czyszczone — zachowanie opisane w komentarzu API („także z przed wywołania”); test drugiego fixture'u wybiera po `id` i liczy `hello`.
  - `[low]` `[reject]` EC: zepsuty albo niepełny `host-literals.json` daje surowy `SyntaxError` — plik pisze `npm run contracts`, nikt go nie edytuje; brak pliku jest obsłużony.
  - `[low]` `[reject]` EC, BH: `withLayoutLink` pod `<body` w komentarzu albo przy doctype bez `<body` — fixture'y są oczyszczone, każdy ma `<body`, a test na kopii bez arkusza nie zależy od tego; fix dodaje gałąź bez znanego wywołania.
  - `[low]` `[reject]` EC: `keyUp` idzie mimo błędu `keyDown` — host wysyła parę tak samo (dwa `SendAsync` bez czekania, `BrowserHost.TrustedKeys.cs:70-72`), plan mówi „jeden po drugim”.
  - `[low]` `[reject]` EC: `deliver(undefined)` i względny `url` w `openFixture` dają mało czytelny błąd — wywołują to tylko testy, błąd jest głośny.
  - `[low]` `[reject]` BH, EC: strażnik arkusza nie łapie `opacity: 0`, `width: 0`, ucieczek CSS, a `//` i `visibility` mogą dawać fałszywe trafienia — lista reguł jest z planu i ticketu (AD-19), `layout.css` ma jeden autor, a fałszywe trafienia nie występują (komentarz bez `//`).
  - `[low]` `[reject]` BH, IA: asercja „czerwono bez arkusza” to złożony predykat, nie sama szerokość 0 — przypadek sprawdza też, że żądanie arkusza dostało `fail`; plan mówi „predykat daje `false`” (macierz).
  - `[low]` `[reject]` BH, VG, EC: `screen` z `screens.json` jest sprawdzany względem drivera tylko dla `browse.html` — wartości wzięte z `screens.test.ts:41-56` (9 plików bazowych); `login.html` → `error` jest rozstrzygnięte `(auto)` w Design Notes; tickety 9–11 sprawdzą ekrany w L3.
  - `[low]` `[reject]` BH: stałe `BINDING_NAME`, `DELIVER_EVENT`, `PAGE_CONFIG_PARAMETER` i `pointer: 'blocked'` skopiowane, a testy pilnują ich tekstem z C# — wybór planu (Design Notes, „wrapper nie jest w `host-literals.json`”), dryf łapie test źródeł.
  - `[false]` `[reject]` BH: wyścig bindingu przy pierwszym `hello` — most strony kolejkuje i ponawia co 50 ms (`bridge.ts` `RETRY_MS`), host działa tak samo; test `hello` przechodzi w każdym biegu.
  - `[false]` `[reject]` BH, EC: brak spacji w `tsconfig.json` — wpis ma spację po przecinku, jak reszta.
  - `[false]` `[reject]` BH: `dispatchedKeys` to zapis zamiaru, nie dostarczenia — plan żąda rejestru synchronicznie w słuchaczu; dostarczenie dowodzi `keydown`/`keyup` w stronie.
  - `[false]` `[reject]` IA: ekran `screen` bywa zgłoszony przed `action` — macierz planu: `hello` i `screen`, potem `action`; intencja (ekran `browse` i ring) jest spełniona.
  - `[low]` `[reject]` EC: wielkość liter nazw plików w `screens-list.ts` — `htmlFiles` z dysku porównywane dokładnie, a fixture-guard wymaga małych liter w praktyce.
  - `[low]` `[reject]` BH: `toHaveLength(19)` zbędne obok `htmlFiles.length` — ticket (verify 3) żąda 19 wprost.
  - `[low]` `[reject]` IA: `npm run test:edge` nie robi `npm run contracts` — skutek opisany w Design Notes, brak pliku daje czytelny błąd z poleceniem.
  - `[low]` `[reject]` IA, BH: `probe` bez udokumentowanej podstawy i bez `$schema` w `screens.json` — podstawa jest w tabeli Design Notes planu; `$schema` zmieniłoby dozwolone pola (macierz: „bez innych pól”).
  - `[low]` `[reject]` IA: widoczność sprawdza tylko poziome granice, krycie i `opacity` nie — reguła z planu (`isInView` drivera, `height > 0`, `visibility`).
  - `[low]` `[reject]` IA: `fixture-guard` i `screens-list.ts` poza listą ticketu — plan listuje oba w zadaniach.

## Design Notes

- Sonda planu (2026-12-06, ALDER B760 Pro RS/D4, Edge `158.0.4370.61`, plik tymczasowy w `web/page/edge/`, usunięty; log `%TEMP%\mediastation-briefs\4.4-plan-probe\probe-1.log`): harness 4.3 + `Runtime.addBinding` i `Page.addScriptToEvaluateOnNewDocument` z wrapperem hosta. Bez `Runtime.enable` przyszły `Runtime.bindingCalled`: `hello` (`webdriver: true`), `screen` `{ browse, root: true }` po ok. 200 ms, `actionResult` `{ target: 'ring' }`; `deliver` z literałami pliku zwrócił `handled`; `trustedKey` ze strony doszedł. Okno headless 756×488. Bez arkusza karty mają szerokość 0, a ring stanął na `navigation+actions+search+icon` (16×6, widoczny). Z arkuszem (niżej, wtedy w `<style>`) ring stanął na `progress-card` 240×135 przy `left` 48. Wniosek: predykat „ring na widocznym elemencie” bez warunku karty przechodzi także bez arkusza, więc nie daje czerwieni z verify (2).
- Decision (2026-12-06 (auto), plan): ring tracera musi stać na karcie rzędu (`[data-uia^="carousel-row-section"] a[data-uia$="-card"]`) i być widoczny według reguły drivera (`isInView`) plus `height > 0` i `visibility`. To zachowanie każdego oczyszczonego zrzutu `browse` (pierwszy klawisz stawia ring na treści), bez tytułów i liczby kart (AD-19).
- Decision (2026-12-06 (auto), plan): arkusz ma adres `<origin>/__ms-l3/layout.css`. AD-19 mówi „pod originem serwisu”, nie podaje ścieżki; prefiks `__ms-l3` nie pokrywa się z żadną ścieżką Netflixa.
- Decision (2026-12-06 (auto), plan): `fixture-guard.test.ts` dostaje wyjątek dla dwóch nazw z AD-19 zamiast przeniesienia plików, bo AD-19 i ticket podają ścieżkę w `fixtures/`.
- Decision (2026-12-06 (auto), plan): bodziec `trustedKey` w teście to `Runtime.evaluate`, które woła binding tak jak strona. Strona nigdy nie prosi o klawisz spoza swojej listy, więc przypadku ujemnego nie da się wywołać inaczej. Reguła AD-19 „inne `Runtime.evaluate` harnessu tylko do asercji na DOM” dotyczy `harness.ts` i ta zostaje spełniona.
- Decision (2026-12-06 (auto), plan): wrapper `BuildInitScript` nie jest w `host-literals.json`, więc harness ma jego kopię; dryf łapie test źródeł z `harness.edge.test.ts` (jak self-test `tools/bug23-monitor.ps1`). `pointer` = `blocked` (domyślna wartość aplikacji przeglądarkowej, `AppsConfig.cs:62`).
- Decision (2026-12-06 (auto), plan): wstrzyknięcie jest zawsze w `openFixture`, bez opcji wyłączenia: host wstrzykuje bundle przy każdym starcie.
- Wartości `screens.json` (`probe`, AD-23: ekran przeglądania, który sonda dryfu ma zapisać; bez `/watch`, bez wpisywania tekstu, bez logowania; listę może zmienić epika sondy). `screen` = nazwa, którą driver zgłasza na tym pliku (`screens.test.ts:41-56`; 10 plików `watch*` ma `data-uia="watch-video"` i nie ma widoku błędu, więc `recognizeScreen` na `/watch/1` daje `watch`):

  | `file` | `screen` | `probe` | powód `probe` |
  |---|---|---|---|
  | `browse.html` | `browse` | `true` | krok `02-browse` zrzutu |
  | `browse-progress-row.html` | `browse` | `false` | zależy od stanu konta (rząd postępu, 7.27) |
  | `error.html` | `error` | `false` | ręczny, `/watch` |
  | `limit.html` | `limit` | `false` | ręczny, stan konta |
  | `login.html` | `error` | `false` | wymaga wylogowania; driver nie zna ekranu, runtime zgłasza `error` po 10 s (ticket 9) |
  | `modal.html` | `modal` | `true` | krok `03-modal` |
  | `profiles.html` | `profiles` | `true` | krok `01-entry` (bramka profili) |
  | `search.html` | `search` | `true` | krok `06-search-results`, adres `/search?q=a` bez wpisywania |
  | `title.html` | `title` | `true` | krok `05-title-url` |
  | 10 plików `watch*.html` | `watch` | `false` | `/watch` poza sondą |

- Wzór `layout.css` (sprawdzony sondą dla `browse`; dev dodaje przyciski i pola):

  ```css
  nav[data-uia="navigation"] { display: flex; height: 80px; }
  a[data-uia^="nav-"] { display: inline-block; width: 100px; height: 40px; }
  [data-uia^="carousel-row-section"] { display: block; height: 160px; }
  [data-uia="carousel-scroller"] { display: flex; }
  a[data-uia$="-card"] { display: block; flex: none; width: 240px; height: 135px; margin-right: 8px; }
  [data-uia^="carousel-hawkins-"] { flex: none; width: 40px; height: 135px; }
  ```

- Skutek: `npm run test:edge` wymaga teraz `npm run contracts` przed sobą (jak `npm test`); bramka ma `npm-contracts` przed wszystkimi krokami `web/`.

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home), sprawdzona 2026-12-06 w sesji planu. Każdy pełny bieg testów: całe wyjście do pliku logu według reguły briefu etapu; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Commands:**
- `npm ci`, `npm run contracts` w `web/` -- expected: kod 0; `web/contracts/host/host-literals.json` istnieje.
- `npm run test:edge` w `web/` -- expected: kod 0, 0 `skipped`; nowe przypadki z macierzy w wyniku; linia `EDGE version=`; zapisać czas biegu.
- Po `npm run test:edge`: `powershell -NoProfile -Command "@(Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | Where-Object CommandLine -like '*ms-l3-edge-*').Count"` -- expected: `0`.
- `npm test` w `web/` -- expected: kod 0; `screens-json.test.ts` i `fixture-guard.test.ts` zielone; 0 trafień `edge.test` w logu.
- `npm run typecheck` w `web/` -- expected: kod 0.
- `git grep -nF -e "const d={json:" -e "dispatchEvent(" -e "windowsVirtualKeyCode" -- web/page/edge/harness.ts` -- expected: kod 1. `git grep -nE "\.skip\(|skipIf|todo\(|import\.meta\.env|NODE_ENV" -- web/page/edge web/page/drivers` -- expected: kod 1 (pliki nieśledzone: `grep -rnE` przed commitem).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.4` -- expected: `GATE PASS`, kod 0; bramka biegnie `dotnet test` z `--filter "Category!=Desktop"` raz (krok `dotnet-test`), więc osobnego `dotnet test` nie ma. `npm run test:edge` nie jest jeszcze krokiem bramki (ticket 8). Ticket nie dodaje kroku bramki, więc bez czasu nowego kroku.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych: headless Edge na fixture'ach to L3 (AD-18, AD-19). Edge z oknem, konto Netflix, `tools/check-*` i aplikacja: `not-applicable`, powód `live checks off`.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-06, baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`; logi w `%TEMP%\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.4-plan-npmci.log`); `npm run contracts` kod 0 (`4.4-plan-contracts.log`); `npm run build:page` kod 0 (`4.4-plan-buildpage.log`).
- `npm test`: kod 0, 63 pliki, 2457 testów passed (`4.4-plan-test-1.log`). Brak czerwonych testów.
- `npm run test:edge`: kod 0, 1 plik, 8 testów passed, 5,6 s, `EDGE version=158.0.4370.61` (`4.4-plan-test-2.log`). Brak czerwonych testów.
- Sonda planu (nie test, plik usunięty): `4.4-plan-probe\probe-1.log`, kod 0. Po biegach 0 procesów `msedge.exe` z `ms-l3-edge-`.

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, route `full`, review `thorough`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`, 2026-12-06.

- Zmiana: harness L3 wstrzykuje bundle jak host (`Page.addScriptToEvaluateOnNewDocument` z wrapperem `BuildInitScript`, `Runtime.addBinding` po bramie i po każdej nawigacji głównej ramki), dostarcza koperty przez `deliver` z literałami z `host-literals.json`, odpowiada na `trustedKey` tylko klawiszami z `trustedPageKeys`, podaje `layout.css` przez `Fetch`. Nowy `screens.json` (19 wpisów) z testem i funkcją `screensListProblems`; tracer na `browse` (ekran `browse`, ring na widocznej karcie) i przypadek bez arkusza (czerwony predykat).
- Pliki: `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts`, `web/page/edge/netflix.edge.test.ts` (nowy), `web/page/drivers/netflix/fixtures/layout.css` (nowy), `fixtures/screens.json` (nowy), `web/page/drivers/screens-list.ts` (nowy), `web/page/drivers/netflix/screens-json.test.ts` (nowy), `fixture-guard.test.ts`, `web/tsconfig.json`; plan.
- Review: 4 lensy, 27 wierszy w Review Triage Log; 7 poprawek (patch, wszystkie low), 20 odrzuconych z powodem w logu; 0 odroczonych (`deferred: []`), brak wpisów DW, brak placeholderów `DW-NEW-4.4-<k>`. `followup_review_recommended: false` (0 poprawek `high`, 0 `medium`).
- Weryfikacja (ALDER; logi w `%TEMP%\mediastation-briefs\`; bieg na `d14243c` + niezacommitowana zmiana, commit zmiany jest w handoffie; wszystkie pozycje żywe `not-applicable`, powód `live checks off`):
  - `npm run test:edge` w `web/`: kod 0, 2 pliki, 17 testów passed, 0 skipped (`4.4-dev-test-1.log` czerwony `trustedKey`, patrz niżej; `4.4-dev-test-2.log` kod 0, 17 passed, 10 s, `EDGE version=158.0.4370.61`). Po poprawkach review: `4.4-dev-test-5.log` kod 0, 18 passed, i `4.4-dev-test-7.log` kod 0, 18 passed, 0 skipped. Procesy `msedge.exe` z `ms-l3-edge-` po biegu: 0.
  - `4.4-dev-test-1.log`: 1 czerwony test, `L3 tracer: the trusted keys of the page > sends input only for the keys of the host list` (runtime połyka `Space` na `body`, patrz Implementation Notes); poprawiony w teście, bieg 2 zielony.
  - `npm test` w `web/`: `4.4-dev-test-3.log` kod 0, 64 pliki, 2477 testów passed, 0 trafień `edge.test`. Po poprawkach: `4.4-dev-test-6.log` kod 1, czerwony `fixture-guard.test.ts > ... layout.css niesie tylko rozmiar i miejsce` (nowy komentarz w `layout.css` zawierał słowo `visibility`; poprawiony), `4.4-dev-test-8.log` kod 0, 64 pliki, 2477 passed, 0 trafień `edge.test`.
  - `npm run typecheck` w `web/`: kod 0 (przed i po poprawkach).
  - `git grep -nF -e "const d={json:" -e "dispatchEvent(" -e "windowsVirtualKeyCode" -- web/page/edge/harness.ts`: kod 1 (brak trafień). `grep` skip/todo/`import.meta.env`/`NODE_ENV` w `web/page/edge` i `web/page/drivers`: brak trafień.
  - `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.4`: `4.4-dev-test-4.log`, kod 0, 1217 s, `GATE PASS` (dotnet-test z `--filter "Category!=Desktop"` w kroku bramki; bieg przed poprawkami review, które zmieniły tylko pliki `web/page` i nie dotykają C#). Po poprawkach powtórzone kroki `npm test`, `typecheck`, `test:edge` osobno (wyżej).
- Matrix Test Audit: tracer na `browse` i bez arkusza i `trustedKey` (spoza listy, z listy) w `netflix.edge.test.ts`; brak plików w `harness.edge.test.ts`; `screens.json` w `screens-json.test.ts` (z przypadkami ujemnymi) — każdy bieg zielony.
- Ryzyka resztkowe: testy zgodności harnessu z hostem (źródła C#, golden) biegną tylko w `npm run test:edge`, a krok bramki `npm-test-edge` dodaje ticket 8; `screen` wpisów innych niż `browse.html` nie jest porównywany z driverem (tickety 9–11).

Etap plan (poprzedni wpis): Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `ba3f8fcdfdb3b0cd45fafc95cfdba836157676f7`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (pliki fixture'ów razem ze zmianą strażnika), AC w Given/When/Then na `npm run test:edge`, `npm test`, `typecheck`, `git grep` i bramce, bez TBD.
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 na master: zgodny. AD-19 nie podaje adresu arkusza, wartości `screen` dla pliku, którego driver nie rozpoznaje (`login.html`), ani źródła wrappera `BuildInitScript` dla harnessu; plan rozstrzyga te punkty jako `(auto)` w Design Notes. Ścieżka `web/contracts/host/host-literals.json` z AD-19 jest zgodna z drzewem: eksport 4.1 pisze tam plik (`SchemaExportTests.cs:57-59`), folder jest poza git (`.gitignore:7`) i powstaje po `npm run contracts`.
- Sonda headless Edge (Design Notes) potwierdziła binding bez `Runtime.enable`, ekran `browse`, `deliver` `handled` i ring na karcie z arkuszem; bez arkusza ring staje na przycisku wyszukiwania, więc asercja wymaga karty rzędu.
- Testy bazowe: `npm test` kod 0 (2457), `npm run test:edge` kod 0 (8). Kod produktu bez zmian.
- `followup_review_recommended: false`: ustawia go tylko Finalize kroku 4 (reguła projektu z 2026-11-15), nie `risk: high` ticketu. `warnings`: brak. Nowe wpisy DW: brak.
