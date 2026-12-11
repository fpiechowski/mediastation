---
title: 'L3: długi tytuł kafla w zbudowanym Shellu (check-shell-long-title)'
type: feature
ticket: '18'
created: '2026-12-11'
status: built
baseline_revision: '14eb1a853f0be85a65fe5ef772f2d81dc7c21970'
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

**Problem:** Pozycja mapy `check-shell-long-title#all` ma status `gap` z właścicielem tej epiki. Żaden test nie mierzy układu zbudowanego Shella w przeglądarce (jedna linia, wielokropek, wysokość kafla, początek i koniec w `tile__line`); `Tile.test.tsx` czyta tylko reguły w `tokens.css`, a pomiar robi dziś tylko żywy check `tools/check-shell-long-title.ps1`.

**Approach:** Harness L3 dostaje `openShell`: podaje pliki zbudowanego Shella (`web/shell/dist`, wynik `npm run build:shell`) przez `Fetch.fulfillRequest` pod adresem pomocniczym `https://shell.l3.invalid` (reszta idzie do `failRequest`), ustawia okno 1920×1080 w skali 1 (`Emulation.setDeviceMetricsOverride`) i rejestruje skrypt mostu testu przed nawigacją. Nowy plik `web/page/edge/shell-long-title.edge.test.ts` daje Shellowi fałszywy `window.chrome.webview` z jednym snapshotem (dwa kafle, jak w skrypcie PS) i mierzy kafel tymi samymi pomiarami co `Get-LayoutProblems` skryptu PS.

## Boundaries & Constraints

**Always:**
- Pomiar = lista pomiarów `tools/check-shell-long-title.ps1` (Design Notes, „Pomiary”), z tolerancją 0,5 px, ten sam snapshot (tytuł syntetyczny 120 znaków ASCII, kafle `Titled` i `Untitled`, stan `background`, `contentTitle` 120 znaków i `null`).
- Shell idzie do strony tylko przez `Fetch.fulfillRequest` harnessu: żądanie głównej sesji pod originem `https://shell.l3.invalid` dostaje plik z folderu Shella, gdy plik istnieje w tym folderze (bez wyjścia poza folder) i ma znany typ (`.html`, `.js`, `.css`, `.woff2`, `.woff`, `.svg`); każde inne żądanie (inny origin, brak pliku, np. `/favicon.ico`, sesja dziecka) idzie do `Fetch.failRequest` z `BlockedByClient`, tak jak dla fixture'ów.
- `openShell` nie rejestruje bundla strony (`runtime.js`): Shell w produkcie go nie ma. Skrypt bundla z wcześniejszego `openFixture` tego biegu `openShell` usuwa przed nawigacją.
- Brak `index.html` w folderze Shella to błąd (FAIL), nigdy skip; komunikat zawiera ścieżkę i `npm run build:shell`. Sprawdzenie biegnie przed jakimkolwiek poleceniem CDP.
- Czekanie na zdarzenie albo stan z limitem, nigdy stały czas jako warunek (DW-463): `waitMessage` na kopertę `ready` Shella (most przekazuje ją do bindingu `__msBridge`), potem jedno `Runtime.evaluate` z `awaitPromise` na stan: dwa kafle, `document.fonts.ready` ze statusem `loaded`, koniec animacji (`document.getAnimations()` → `finished`) zamiast 500 ms skryptu PS.
- Każdy przypadek z Edge: jeden start Edge (`launchEdge` w przypadku, `close` w `afterEach`, folder w `tempRoot` jak w `netflix-playback.edge.test.ts`) i `expect(run.errors).toEqual([])`.
- Pliki `.ts` jak w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku; pomocniki lokalne w pliku testu (ticket 15 robi wspólne).

**Never:**
- Zmiana Shella (`web/shell/**`, w tym `tokens.css`, `Tile.tsx`, `vite.config.ts`), `tools/cdp.mjs`, `tools/cdp.d.mts`, plików C# w `tests/` i `src/`, `tools/run-gates.ps1`, `tools/check-shell-long-title.ps1`, `ci.yml`, `web/package.json`, `web/vitest.config.ts`, `web/vitest.edge.config.ts`, `web/tsconfig.json`, istniejących plików `*.edge.test.ts`, `fixture-cases.ts`, `page-steps.ts`, `collect-fixture-cases.mjs`, `tools/l3-fixture-cases.mjs`, `tools/l3-mutation.test.mjs`.
- Zmiana zachowania `openFixture` dla fixture'ów (te same żądania spełnione i odrzucone, ten sam skrypt bundla).
- Budowanie Shella w teście (`vite build`, `npm run build:shell` z testu): bramka buduje go w kroku `npm-build-shell` przed `npm-test-edge`.
- Serwer HTTP, port lokalny albo `file://` dla Shella (tylko `Fetch`, AD-19).
- Zmiana `tools/coverage-map.json` (tylko ticket 14), architektury, starych wpisów DW. Wpis DW-410.
- Uruchomienie `tools/check-shell-long-title.ps1` bez `-SelfTest` (żywy check), Edge z oknem, aplikacja, konto Netflix, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zbudowany Shell, długi tytuł (`check-shell-long-title#all`) | `web/shell/dist` z bramki albo `npm run build:shell`; snapshot z dwoma kaflami; okno 1920×1080, skala 1 | `layoutProblems(layout)` = `[]`; koperta `ready` w `run.messages`; spełnione żądania: `Document` `index.html`, `Script` `.js`, `Stylesheet` `.css` (wszystkie spełnione pod `https://shell.l3.invalid/`); `run.errors` puste | — |
| Kopia Shella bez wielokropka (verify 2) | kopia `dist` w folderze tymczasowym; w zbudowanym arkuszu (`assets/*.css`, `tokens.css` po budowie) reguła `.tile__title` bez `text-overflow:ellipsis` | `layoutProblems` zawiera problem `text-overflow of the title: clip`; przypadek zielony, bo oczekuje tej czerwieni | reguła nie znaleziona w kopii (zmiana formatu budowy): błąd z nazwą reguły, przypadek czerwony |
| Brak zbudowanego Shella (verify 3) | folder bez `index.html` | błąd z tą ścieżką i tekstem `npm run build:shell`, przed startem Edge | — |
| Reguła podawania plików | adresy: `/`, `/index.html`, `/assets/<plik>.js`, inny origin, plik spoza folderu (`%2e%2e`), brak pliku, nieznane rozszerzenie | `/` i `/index.html` → `index.html`; plik z folderu → ten plik z typem; reszta → `null` (`failRequest`) | — |
| Ocena układu (bez Edge) | układ dobry ze skryptu PS i 15 jego mutacji (`Invoke-SelfTest`) | dobry i „rounding in the height” → `[]`; każda inna mutacja → co najmniej 1 problem | — |

</intent-contract>

## Code Map

- `tools/check-shell-long-title.ps1` (tylko do odczytu; żywy check, nie uruchamiać bez `-SelfTest`) -- źródło pomiaru: snapshot `:196-203`, fałszywy most `:204-216`, wyrażenie pomiaru `$measure` `:217-233`, `Get-LayoutProblems` `:51-75` (tolerancja `$ToleranceP = 0.5` `:49`), przypadki self-testu `:78-108`, okno 1920×1080 skala 1 `:291`, gotowość „2 kafle i fonty `loaded`” `:301`, 500 ms na przejście fokusu `:305` (L3 czeka na koniec animacji, nie na czas).
- `web/page/edge/harness.ts` (zmiana) -- `launchEdge` `:231`; stan `fixture` `:263` i handler `Fetch.requestPaused` `:421-446` (dodać gałąź Shella, nie zmieniać gałęzi fixture'u); `initScriptId` `:264` i jego usuwanie `:546-551`; `openFixture` `:531-581` (wzór czekania na `Page.loadEventFired` i `settle`); `readRuntimeSource` `:212` (wzór błędu z podpowiedzią komendy); interfejs `EdgeRun` `:82-118` (dodać `openShell`); zwracany obiekt `:650`. Plik poza `tsc` (`web/tsconfig.json` `exclude: page/edge`).
- `web/shell/src/stage.ts:2-3` (tylko do odczytu) -- `STAGE_WIDTH`/`STAGE_HEIGHT` 1920×1080: rozmiar okna `openShell` bierze z importu, nie z literału.
- `web/shell/vite.config.ts` (tylko do odczytu) -- `base: './'`, `outDir: 'dist'`: `index.html` ładuje `./assets/index-<hash>.js` (`type="module" crossorigin`) i `./assets/index-<hash>.css`; fonty `@fontsource` jako `.woff2`/`.woff` w `assets/`.
- `web/shell/src/bridge.ts:143-184` (tylko do odczytu) -- `connectBridge`: wysyła `{v:1,type:'ready',payload:null}` przez `window.chrome.webview.postMessage` i przyjmuje `snapshot`; `isSnapshot` `:79-92` odrzuca snapshot ze złym polem (wtedy brak kafli).
- `web/shell/src/Tile.tsx:21-45` i `web/shell/src/tokens.css:431-487` (tylko do odczytu) -- klasy `tile`, `tile__meta`, `tile__name`, `tile__line`, `tile__titled-edge`, `tile__title`; reguła `.tile__title` z `text-overflow: ellipsis` `:482-487` (po budowie: `.tile__title{white-space:nowrap;text-overflow:ellipsis;min-width:0;overflow:hidden}`; ta sama deklaracja jest też w `.tile__name` i `.config-error__where`, więc mutacja zmienia tylko blok `.tile__title`).
- `src/MediaStation.App/Shell/ShellOrigin.cs:28-30` (tylko do odczytu) -- origin produktu `https://shell.mediastation.example/index.html`; L3 używa adresu pomocniczego (Design Notes).
- `tools/cdp.mjs:250-277` (bez zmian) -- tryb `fixture` po swoim `Fetch.enable` przepuszcza `Emulation.setDeviceMetricsOverride`, `Page.addScriptToEvaluateOnNewDocument`, `Runtime.evaluate` (sonda 1 i 2).
- `web/page/edge/netflix-playback.edge.test.ts` (tylko do odczytu) -- wzór pliku: nagłówek, `newRoot`/`afterEach`/`close`, `launchEdge({ tempRoot })`.
- `web/page/edge/collect-fixture-cases.mjs`, `tools/l3-fixture-cases.mjs` (bez zmian) -- przypadek bez `meta.fixtures` ma `fixtures: null` i nie liczy się dla żadnego pliku fixture'u; nowe przypadki nie są `fixtureCase`.
- `web/vitest.config.ts:20` i `web/vitest.edge.config.ts:10` (bez zmian) -- `exclude` z `**/*.edge.test.ts` obejmuje `page/` i `shell/`; `include: ['**/*.edge.test.ts']` też; `server.fs.allow: ['.']` pozwala czytać `web/shell/`.
- `tools/run-gates.ps1:190-193` (bez zmian) -- krok `npm-build-shell` (5) biegnie przed `npm-test-edge` (8), więc `web/shell/dist` istnieje w bramce bez dodatkowego budowania.
- `tests/MediaStation.Core.Tests/BrowserAutomationGuardTests.cs` (bez zmian) -- strażnik L0 czyta specyfikatory modułów `web/**/*.ts`: nowy kod importuje tylko `node:*`, `vitest`, `./harness` i `../../shell/src/stage`.
- `tools/coverage-map.json:473-476` (bez zmian; ticket 14) -- `check-shell-long-title#all`, `gap`, właściciel ta epika.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/harness.ts` -- (a) stała `SHELL_ORIGIN = 'https://shell.l3.invalid'`, `SHELL_DIR` = `web/shell/dist` (z `import.meta.url`), import `STAGE_WIDTH`, `STAGE_HEIGHT` z `../../shell/src/stage`; (b) eksport `readShellIndex(dir = SHELL_DIR)` (błąd: `index.html of the built Shell not found: <path>; run \`npm run build:shell\` in web/`) i czysta `shellFileFor(url, dir)` (ścieżka pliku albo `null`, reguła z Boundaries) oraz `SHELL_TYPES`; (c) stan `shell: { dir } | null` obok `fixture`; w handlerze `Fetch.requestPaused` gałąź Shella (główna sesja, `shellFileFor` ≠ `null` → `fulfillRequest` z `Content-Type` z `SHELL_TYPES` i treścią pliku jako bajty base64; inaczej `failRequest`), gałąź fixture'u bez zmian; (d) `openShell({ dir?, bridge })` w `EdgeRun`: `readShellIndex` przed CDP, `fixture = null`, `shell = { dir }`, usunięcie skryptu bundla i poprzedniego skryptu mostu (`Page.removeScriptToEvaluateOnNewDocument`), `Emulation.setDeviceMetricsOverride` (`STAGE_WIDTH`×`STAGE_HEIGHT`, `deviceScaleFactor: 1`, `mobile: false`), `Page.addScriptToEvaluateOnNewDocument` z `bridge`, `Page.navigate` na `${SHELL_ORIGIN}/index.html`, czekanie na `Page.loadEventFired` i `settle` jak w `openFixture`; (e) `openFixture` ustawia `shell = null`; (f) nagłówek pliku: jedno zdanie o `openShell`. -- ticket: „harness podaje zbudowany Shell … przez `Fetch.fulfillRequest` pod adresem pomocniczym”.
- [x] `web/page/edge/shell-long-title.edge.test.ts` -- nowy plik: nagłówek (co mierzy, skąd pomiary, że Shell idzie przez `Fetch`, most fałszywy jak w skrypcie PS, czego nie sprawdza); `SNAPSHOT` i `bridgeScript()` (most przekazuje każdą wiadomość Shella do `window.__msBridge` jako JSON i na `ready` wysyła `snapshot`); `MEASURE` (wyrażenie `$measure` skryptu PS, wynik jako obiekt); `waitShellReady(run)` (jedno `Runtime.evaluate` z `awaitPromise`: dwa kafle przez `MutationObserver` albo od razu, `document.fonts.ready`, potem `Promise.all(document.getAnimations().map(a => a.finished))`; limit w stronie, błąd z opisem stanu); `layoutProblems(layout)` (port `Get-LayoutProblems`, te same teksty problemów); `copyShellWithoutEllipsis(root)` (najpierw `readShellIndex(SHELL_DIR)`, potem kopia `SHELL_DIR`, w jednym pliku `assets/*.css` blok `.tile__title{…}` bez `text-overflow:ellipsis`; dokładnie jedna zmiana, inaczej błąd); przypadki z tabeli Design Notes. -- verify (1), (2), (3).
- [x] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge`, przyrost bramki), liczby przypadków, logi i czerwone testy w `## Verification`; zamknięcie pozycji mapy i przegląd verify (1)–(4) w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą i `web/shell/dist` z `npm run build:shell` na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy z 5 przypadków `shell-long-title.edge.test.ts` ma `passed`, 0 `skipped`, łącznie 106 testów (101 + 5), a `node ../tools/l3-fixture-cases.mjs <plik>` daje te same liczby co baza dla 19 plików i brak `L3 FIXTURE-UNKNOWN`.
- Given kopia robocza, w której przypadek długiego tytułu podaje `copyShellWithoutEllipsis` zamiast `SHELL_DIR` (zmiana cofnięta po biegu), when biegnie `npx vitest run --config vitest.edge.config.ts page/edge/shell-long-title.edge.test.ts` w `web/`, then kod ≠ 0, a komunikat przypadku zawiera `text-overflow of the title: clip`; po `git checkout --` ten sam bieg ma kod 0.
- Given kopia robocza, w której `layoutProblems` pomija sprawdzenie `overflow` (zmiana cofnięta po biegu), when biegnie ten sam plik, then przypadek kopii bez wielokropka i przypadek oceny układu są czerwone; po cofnięciu kod 0.
- Given `web/shell/dist` przeniesiony na czas biegu poza `web/shell` (przywrócony po biegu), when biegnie `npx vitest run --config vitest.edge.config.ts page/edge/shell-long-title.edge.test.ts -t "long title"`, then kod ≠ 0, a oba przypadki z Edge są `failed` (nie `skipped`, nie `passed`) z komunikatem, który zawiera `npm run build:shell` i ścieżkę `web\shell\dist\index.html`. (Przypadki bez Edge filtr `-t` pomija; to nie jest skip w bramce.)
- Given ta gałąź, when biegnie `npm test -- --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0 i raport nie ma pliku `shell-long-title.edge.test.ts`; `npm run typecheck` kod 0.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.18` (dev albo bramka scalenia Epic Leada), then ostatnia linia `GATE PASS` (w tym `dotnet-test` z `--filter "Category!=Desktop"`) i linia `RUNNER vitest-edge passed=106 failed=0 skipped=0`.
- Given ta gałąź, when czytamy `git diff --stat 14eb1a853f0be85a65fe5ef772f2d81dc7c21970`, then zmienione są tylko `web/page/edge/harness.ts`, `web/page/edge/shell-long-title.edge.test.ts` i ten plan (plus `deferred-work.md`, gdy dev albo review doda wpis `DW-NEW-4.18-<k>`).

## Implementation Notes

Dev, ALDER, 2026-12-11, baza `14eb1a853f0be85a65fe5ef772f2d81dc7c21970`. Plan wykonany bez odchyleń od Design Notes.

- `web/page/edge/harness.ts`: stałe `SHELL_ORIGIN`, `SHELL_DIR`, `SHELL_TYPES`; `readShellIndex`, `shellFileFor`; stan `shell`; gałąź Shella w `Fetch.requestPaused` (tylko sesja główna; plik z folderu albo `failRequest`); `openShell({ dir?, bridge })`. Dwa pomocniki wyjęte z `openFixture` bez zmiany jego zachowania: `dropInitScript` (usuwa skrypt poprzedniego otwarcia) i `navigateAndLoad` (`Page.navigate`, `Page.loadEventFired`, `settle`). `openFixture` ustawia `shell = null`.
- `web/page/edge/shell-long-title.edge.test.ts`: 5 przypadków z Design Notes (2 z Edge, 3 bez). Most, snapshot, `MEASURE` i `layoutProblems` jak w `check-shell-long-title.ps1`. Gotowość: koperta `ready` (`waitMessage`), potem jedno `Runtime.evaluate` z `awaitPromise` (dwa kafle, fonty `loaded`, animacje `finished`, limit 15 s w stronie).
- Decyzja dev (2026-12-11 (auto)): przypadek 1 sprawdza też okno (`innerWidth`, `innerHeight`, `devicePixelRatio` = 1920, 1080, 1) i to, że żądania `Font` i `Image` nie są odrzucone (po przeglądzie). Przypadek 2 oczekuje dokładnie jednego problemu: `text-overflow of the title: clip`.
- Weryfikacja AC 2, 3, 4 na commicie `e5cf133b7cbfb7dd769a075c855b4f137a4756f5` (mutacja, bieg czerwony, `git checkout --`, bieg zielony): w `## Verification`.
- Przegląd verify (1)–(4) ticketu: (1) przypadek 1 zielony, ten sam zestaw pomiarów co skrypt PS; (2) przypadek 2 zielony, oczekuje czerwieni `text-overflow of the title: clip` (kopia zbudowanego arkusza w `ms-l3-shell-*`, nie `tokens.css` ze źródeł: Design Notes); (3) `readShellIndex` i `openShell` dają błąd z `npm run build:shell` i ścieżką (AC 4, przypadek 3); (4) `npm test` nie ma nowego pliku, `typecheck` zielony, `dotnet test --filter "Category!=Desktop"` zielony w bramce, `GATE PASS`, `vitest-edge` `skipped=0`. Żywy check `tools/check-shell-long-title.ps1`: `not-applicable`, powód `live checks off`.
- Zamknięcie pozycji mapy (zapis w planie; mapę zmienia ticket 14): `check-shell-long-title#all` = `vitest-edge:page/edge/shell-long-title.edge.test.ts#L3 Shell: the long title of a tile in the built Shell > the long title stays in one line, cut by an ellipsis, as high as the tile with no title`.
- Brak nowych wpisów DW. Brak tekstu AD-19 o L3 na zbudowanym Shellu: do `Open` (Winston), bez zmiany architektury.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 22 findings — high 0, medium 0, low 19, false 3, maybe-false 0
- findings:
  - `[low]` `[patch]` (Blind) nieudane żądanie fontu lub obrazu nie jest sprawdzane w przypadku 1; font odrzucony zostawia linię w foncie zapasowym — dodano `Font` i `Image` do listy typów, które nie mogą być odrzucone; bieg zielony.
  - `[low]` `[patch]` (Blind) dwa kafle o innych nazwach dają `TypeError` w `layoutProblems` — dodano wynik `the tiles are not named Titled and Untitled`.
  - `[low]` `[reject]` (Blind) `openShell` zostawia nadpisanie okna, nie czyści tablic, ustawia stan przed `await` — nikt nie miesza `openFixture` i `openShell` w jednym biegu; poprawka dotykałaby `openFixture` (Never: zmiana zachowania `openFixture`).
  - `[low]` `[patch]` (Blind) komentarz tabeli przypadków mówi „0/1”, a pole jest typu bool — komentarz poprawiony; słabsze asercje i brakujące przypadki odrzucone (port 1:1 self-testu skryptu PS, ta sama pokrywa).
  - `[low]` `[reject]` (Blind) czekanie na gotowość nie kończy się przy animacji nieskończonej — zawodzi głośno po 15 s z opisem stanu, a Shell nie ma dziś takiej animacji (sonda: 0); nie ma ukrytego przejścia.
  - `[low]` `[reject]` (Blind) snapshot i most kopiowane ręcznie — zła zmiana kontraktu kończy się głośno (`tiles: 0` po limicie), nie zielonym biegiem.
  - `[low]` `[reject]` (Blind) regex arkusza zależy od formatu budowy — zła liczba trafień to błąd z nazwą reguły (przypadek czerwony), nie ukryte przejście; plan to przewiduje (macierz, wiersz 2).
  - `[low]` `[reject]` (Blind) tekst `wstrzymane` zakodowany na stałe — ten sam tekst co w skrypcie PS; zmiana tekstu Shella zawodzi głośno.
  - `[low]` `[reject]` (Blind) `shellFileFor` składa wielkość liter na każdym OS i nie używa `realpath` — folder to lokalny wynik budowy na Windows; junction w `dist` nie jest realnym scenariuszem.
  - `[low]` `[reject]` (Blind) komentarze łamią ASD-STE100 — kosmetyka; istniejące pliki mają ten sam styl, przepisywanie jest poza zakresem.
  - `[low]` `[reject]` (Edge) nadpisanie okna wycieka do `openFixture` — jak wiersz 3.
  - `[low]` `[patch]` (Edge) kafle o innych nazwach: `TypeError` — ta sama przyczyna co wiersz 2; naprawione razem.
  - `[low]` `[reject]` (Edge) animacja nieskończona — jak wiersz 5.
  - `[low]` `[reject]` (Edge) brak `assets/` daje surowy `ENOENT` — komunikat nazywa ścieżkę; brak `assets/` przy istniejącym `index.html` nie wynika z budowy Vite.
  - `[low]` `[reject]` (Edge) stan `shell` ustawiony przed `await` — jak wiersz 3.
  - `[low]` `[reject]` (Edge) junction w folderze Shella — jak wiersz 9.
  - `[low]` `[patch]` (VG) brak przypadku folderu-sąsiada o wspólnym prefiksie (`shell-evil`) — dodano folder i dwa adresy do przypadku 4; mutacja (sprawdzenie samego prefiksu) daje czerwony przypadek (`4.18-dev-mut-prefix.log`).
  - `[low]` `[reject]` (VG) `dropInitScript` po `openFixture` nie ma testu — ten sam kod już biegnie w teście dwóch `openFixture` w jednym biegu (`netflix.edge.test.ts`); nikt nie miesza obu otwarć.
  - `[false]` (Intent) negatyw edytuje zbudowany arkusz, nie `tokens.css` — decyzja (auto) w Design Notes: Edge dostaje tylko wynik budowy, budowa w teście jest poza ticketem.
  - `[false]` (Intent) brak zbudowanego Shella sprawdzony na folderze tymczasowym — ścieżka `openShell` i `copyShellWithoutEllipsis` też biegnie przez `readShellIndex(SHELL_DIR)`; AC 4 (bieg z przeniesionym `dist`) dał czerwone oba przypadki z Edge.
  - `[low]` `[patch]` (Intent) font i obraz bez asercji — to samo co wiersz 1.
  - `[false]` (Intent) `npm run test:edge` samo nie buduje Shella — projekt tak chce (bramka buduje w kroku `npm-build-shell`); brak buildu to FAIL z podpowiedzią.

## Design Notes

**Pomiary** (z `Get-LayoutProblems` w `tools/check-shell-long-title.ps1:51-75`; tolerancja 0,5 px; `titled` = kafel `Titled`, `plain` = kafel `Untitled`, oba z `.tile__name`):
1. `tiles` = 2 (dwa `.tile`, oba nazwane); inaczej stop.
2. wysokość `.tile__meta`: |titled − plain| ≤ 0,5.
3. wysokość `.tile__line`: |titled − plain| ≤ 0,5.
4. `plain`: 0 spanów tytułu; tekst linii kończy się `wstrzymane` i nie ma `,`.
5. `titled`: 3 spany (`.tile__title` + 2 `.tile__titled-edge`); inaczej stop.
6. długość tekstu `.tile__title` = 120.
7. `scrollWidth` > `clientWidth` (tytuł ucięty); `clientWidth` > 0.
8. `getComputedStyle(.tile__title).textOverflow` = `ellipsis`.
9. tekst końca (`.tile__titled-edge` nr 2) = `, wstrzymane`.
10. początek i koniec: szerokość > 0, prostokąt w prostokącie `.tile__line` (±0,5).

Liczby z sondy 1 (headless Edge 158.0.4370.61, ALDER): `metaHeight` 74.796875 w obu kaflach, `lineHeight` 33.796875 w obu, tytuł 120 znaków, `scrollWidth` 1308, `clientWidth` 309, `textOverflow` `ellipsis`, koniec `, wstrzymane` (szerokość 140.67, w linii 124–668), początek szerokość 71.84; `innerWidth`×`innerHeight` 1920×1080, `devicePixelRatio` 1. Przypadek nie porównuje tych liczb z literałami (zależą od fontu i Edge); porównuje kafle między sobą, jak skrypt PS.

**Przypadki** (tytuły po angielsku; dev może je skrócić, sens zostaje; ticket 14 cytuje je jako `vitest-edge:page/edge/shell-long-title.edge.test.ts#<suite> > <case>`):

| Nr | Zestaw | Przypadek | Edge | Pozycja / verify |
|---|---|---|---|---|
| 1 | `describe('L3 Shell: the long title of a tile in the built Shell')` | `the long title stays in one line, cut by an ellipsis, as high as the tile with no title` | tak | `check-shell-long-title#all`, verify (1) |
| 2 | to samo | `a copy of the built Shell without the ellipsis of .tile__title gives the problem text-overflow` | tak | verify (2) |
| 3 | `describe('L3 Shell: the rules without Edge')` | `a missing built Shell fails with the hint npm run build:shell` | nie | verify (3) |
| 4 | to samo | `the files of the built Shell are served only from its folder, under the helper origin` | nie | reguła `shellFileFor` |
| 5 | to samo | `the layout rules of check-shell-long-title.ps1 pass the good layout and fail each changed one` | nie | port self-testu PS |

Razem 2 przypadki z Edge i 3 bez Edge. Przypadki 3 i 4 pracują na folderze tymczasowym, który tworzą same (brak `index.html`; kilka małych plików i plik obok folderu), więc nie zależą od `web/shell/dist`. Przypadek 1 sprawdza też `run.requests`: każde spełnione żądanie jest pod `https://shell.l3.invalid/`, a `index.html`, plik `.js` i plik `.css` są spełnione.

**Szkic mostu** (dev może zmienić kształt, nie zachowanie):

```ts
const bridgeScript = (snapshot: unknown): string => `(() => {
  const listeners = [];
  window.chrome = { webview: {
    addEventListener: (_type, listener) => listeners.push(listener),
    removeEventListener: () => {},
    postMessage: (message) => {
      window.${BINDING_NAME}(JSON.stringify(message));   // the harness records it: waitMessage(ready)
      if (message.type !== 'ready') return;
      setTimeout(() => listeners.forEach((l) => l({ data: { v: 1, type: 'snapshot', payload: ${JSON.stringify(snapshot)} } })), 0);
    },
  } };
})();`;
```

- Decision (2026-12-11 (auto), Plan 4.18): Shella da się zmierzyć bez hosta. Sonda 1: Shell z `web/shell/dist` przez `Fetch.fulfillRequest` pod `https://shell.l3.invalid`, fałszywy most przez `Page.addScriptToEvaluateOnNewDocument`, okno 1920×1080 skala 1; koperta `ready` Shella przez binding, dwa kafle i fonty `loaded` 147 ms po nawigacji, 0 animacji po `finished`, wszystkie pomiary jak w skrypcie PS (liczby wyżej). Transport hosta (WebView2 `postMessage`) zastępuje fałszywy most, tak jak w skrypcie PS; stan daje snapshot. Wyjście „`live-only` w tickecie 14” z opisu ticketu nie jest potrzebne.
- Decision (2026-12-11 (auto), Plan 4.18): adres pomocniczy `https://shell.l3.invalid` (domena `.invalid`, RFC 6761, nigdy nie rozwiązuje się, więc żądanie, które ominęłoby `Fetch`, nie trafi do sieci), nie origin produktu `shell.mediastation.example` z `ShellOrigin.cs`: tekst ticketu mówi „adres pomocniczy”, a Shell w produkcie nie zależy od originu (CSP `'self'`, ścieżki względne, `base: './'`); `https` daje `isSecureContext` jak w WebView2 (sonda 1: `true`). Odrzucone: serwer HTTP na porcie jak w skrypcie PS (ticket każe `Fetch`; AD-19 nie zna portu dla L3).
- Decision (2026-12-11 (auto), Plan 4.18): `openShell` jest w harnessie, a most, snapshot i pomiar w pliku testu: harness podaje pliki i okno (zasada `Fetch` jest jedna dla fixture'ów i Shella), test daje stan. Bundel strony nie biegnie w dokumencie Shella; binding `__msBridge` zostaje (harness dodaje go po każdej nawigacji), a most testu przez niego zgłasza `ready`. W produkcie Shell nie ma bindingu; to nie zmienia układu.
- Decision (2026-12-11 (auto), Plan 4.18): plik testu w `web/page/edge/`, obok harnessu (poza `tsc`, który nie ma typów Node; plik w `web/shell/src/` wszedłby do `typecheck`). `web/vitest.config.ts` i `web/vitest.edge.config.ts` już wykluczają i obejmują `**/*.edge.test.ts` w `page/` i `shell/`: bez zmian.
- Decision (2026-12-11 (auto), Plan 4.18): verify (2) „kopia `tokens.css` bez reguły wielokropka w folderze tymczasowym” czytam jako kopię zbudowanego Shella, w której zbudowany arkusz (`tokens.css` po `vite build`, `assets/index-<hash>.css`) nie ma `text-overflow:ellipsis` w bloku `.tile__title`: Edge dostaje tylko wynik budowy, a budowa w teście jest poza ticketem (Never). Sonda 2: `textOverflow` `clip`, wysokości bez zmian, więc tylko pomiar 8 to łapie; to dowód, że pomiar jest potrzebny. Kopia leży w folderze tymczasowym przypadku (`ms-l3-shell-*` w `tempRoot`), usuwana w `afterEach`.
- Decision (2026-12-11 (auto), Plan 4.18): czekanie. Skrypt PS śpi 500 ms po przejściu fokusu; L3 czeka na stan (`document.getAnimations()` → `finished`), sonda 1: 0 animacji po czekaniu. Gotowość: koperta `ready` (`waitMessage`), potem jedno `Runtime.evaluate` z `awaitPromise` (dwa kafle, `document.fonts.ready`, animacje), limit 15 s w stronie.
- Decision (2026-12-11 (auto), Plan 4.18): czas bramki. Sonda: bieg z Edge 2,3 s (start, Shell, pomiar, zamknięcie), kopia `dist` ok. 2 MB. Szacunek: `npm-test-edge` ok. +5 s (2 starty Edge), bez kroku budowania (krok `npm-build-shell` już jest, 2,9 s na ALDER). Dev mierzy krok `npm-test-edge` i podaje przyrost wobec 4.17 (95,8 s). DW-410 nie jest częścią tego ticketu.
- Decision (2026-12-11 (auto), Plan 4.18): AD-19 nie ma tekstu o L3 na zbudowanym Shellu (Shell przez `Fetch` pod adresem pomocniczym, fałszywy `window.chrome.webview`, bez bundla strony, okno z `stage.ts`). Do `Open` (Winston), bez zmiany architektury.

## Verification

**Commands:**
- `npm ci`, `npm run contracts`, `npm run build:shell` i `npm run build:page` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.18-dev-edge.vitest.json"` w `web/` -- expected: kod 0, 106 przypadków `passed`, 0 `skipped`; zapisać czas.
- `node ../tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.18-dev-edge.vitest.json` w `web/` -- expected: kod 0, liczby z AC 1.
- AC 2, AC 3 i AC 4 (raz każde, po commicie kodu): zmiana w kopii roboczej (albo przeniesienie `dist`), bieg z AC, potem `git checkout -- web/page/edge/shell-long-title.edge.test.ts` (albo powrót `dist`) i ten sam bieg -- expected: pierwszy bieg kod ≠ 0 z komunikatem z AC, drugi kod 0; `git status` czysty.
- `npm test -- --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.18-dev-npmtest.vitest.json"` i `npm run typecheck` w `web/` (albo w bramce) -- expected: kod 0; brak `shell-long-title.edge.test.ts` w raporcie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-shell-long-title.ps1 -SelfTest` -- expected: `SELFTEST PASS` (skrypt bez zmian; self-test, nie żywy check).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.18` -- expected: `GATE PASS`; najwyżej dwa pełne biegi bramki w etapie dev; `dotnet test` tylko z `--filter "Category!=Desktop"` (krok bramki); zapisać czas kroku `npm-test-edge` i całej bramki, linie `RUNNER vitest-edge`, `DOTNET`, `MAP`, `EDGE`. Przy `FAIL gate-mutex` albo `gate-logdir`: could-not-run, bieg jeszcze raz z nowym `-Ref`. Czerwony `MoonlightAppModeLoopTests` (znany pod obciążeniem, DW-434/DW-463): nazwać w planie, nie ukrywać.
- Po biegach: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`; brak folderów `ms-l3-shell-*` w folderze tymczasowym.
- `git diff --stat 14eb1a853f0be85a65fe5ef772f2d81dc7c21970` -- expected: tylko pliki z AC 7.
- Każdy pełny bieg testów (`npm run test:edge`, `npm test`, bramka): całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.18-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-shell-long-title.ps1` (żywy bieg, krok `all`): `not-applicable`, powód `live checks off`. Aplikacja, Shell w WebView2 na UM760, Edge z oknem: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` to L3 (AD-18, AD-19), nie żywy check.

**Record (plan, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11, commit `14eb1a853f0be85a65fe5ef772f2d81dc7c21970`, bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `git merge-base --is-ancestor 14eb1a853f0be85a65fe5ef772f2d81dc7c21970 HEAD` kod 0; gałąź `ticket/4.18-l3-dlugi-tytul-kafla-w-zbudowanym-shellu`; drzewo czyste. `tickets.py find` bez aktywnej inicjatywy w worktree: wywołany z folderem epiki (bez kopii `config.user.toml`).
- `npm ci` kod 0 (`4.18-plan-npmci.log`); `npm run contracts` kod 0, 9,8 s (`4.18-plan-contracts.log`); `npm run build:shell` kod 0, 2,9 s (`4.18-plan-buildshell.log`); `npm run build:page` kod 0 (`4.18-plan-buildpage.log`). `web/shell/dist`: `index.html`, `assets/index-uNBbli5B.js`, `assets/index-CXW5P2ht.css`, 8 plików fontów (`.woff2`, `.woff`).
- Sonda 1 (skrypt Node poza repo, `4.18-probe\probe.mjs`; tryb `fixture` klienta `tools/cdp.mjs`, flagi Edge z `edgeArguments`): `node probe.mjs <repo> https://shell.l3.invalid` kod 0, 2,3 s (`4.18-plan-probe-1.log`). Edge `158.0.4370.61`. Żądania: `Document` `index.html`, `Script` `.js`, `Stylesheet` `.css`, `Font` roboto-flex latin i material-symbols `.woff2` spełnione; `Other` `/favicon.ico` odrzucone. Koperta `ready` przez binding; gotowość 147 ms; fonty `Roboto Flex Variable`, `Material Symbols Rounded`; `isSecureContext` `true`; `transform` stage `matrix(1, 0, 0, 1, 0, 0)`; pomiary w Design Notes; `Get-LayoutProblems` dla tych liczb: 0 problemów.
- Sonda 2 (ten sam skrypt, `mutate`: blok `.tile__title` bez `text-overflow:ellipsis` w treści arkusza): kod 0, 2,3 s (`4.18-plan-probe-2.log`): `textOverflow` `clip`, wysokości `.tile__meta` i `.tile__line` bez zmian, `scrollWidth` 1308 > `clientWidth` 309. Procesy `msedge.exe` z `ms-l3-edge-*` po sondach: 0; `git status` czysty.
- (1) Bieg bazowy: `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.18-plan-edge.vitest.json"` w `web/`: kod 0, 97,7 s, 8 plików, 101 testów `passed`, 0 czerwonych (`4.18-plan-test-1.log`). `node ../tools/l3-fixture-cases.mjs`: kod 0 (`4.18-plan-l3cases.log`); `browse-progress-row` 5, `browse` 10, `error` 5, `limit` 2, `login` 4, `modal` 7, `profiles` 5, `search` 4, `title` 4, `watch-audio-subtitle` 5, `watch-bar` 4, `watch-episodes` 4, `watch-next-episode` 2, `watch-series-end` 2, `watch-skip-intro` 3, `watch-speed` 3, `watch-still-watching` 2, `watch-volume` 3, `watch` 5; bez `L3 FIXTURE-UNKNOWN`. Procesy `msedge.exe` z `ms-l3-edge-*` po biegu: 0.
- `npm test`, `npm run typecheck` (poza `build:shell`), `dotnet test` i bramka: nie uruchomione w etapie plan (bez zmian kodu); biegną w etapie dev.

**Record, etap dev (ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`, nazwy `4.18-dev-*`):**
- Gałąź `ticket/4.18-l3-dugi-tytul-kafla-w-zbudowanym-shellu`. Commity: `e5cf133b7cbfb7dd769a075c855b4f137a4756f5` (harness, plik testu), `82716bd8fb49ac43939bc946918f0d5fb968fe9f` (poprawki po przeglądzie: font/obraz, nazwy kafli, folder-sąsiad). Kod bez zmian po `82716bd8…`.
- `git merge-base --is-ancestor 14eb1a85… HEAD` kod 0. `_bmad/custom/config.user.toml` skopiowany do worktree (plik ignorowany przez git) dla `tickets.py find`.
- `npm run contracts`, `npm run build:shell`, `npm run build:page` w `web/`: kod 0 (`…-contracts.log`, `…-build-shell.log`, `…-build-page.log`).
- Nowy plik, `npx vitest run --config vitest.edge.config.ts page/edge/shell-long-title.edge.test.ts`: na `e5cf133b…` kod 0, 5 passed, 10,2 s (`4.18-dev-new-1.log`); na `82716bd8…` kod 0, 5 passed (`4.18-dev-new-2.log`).
- AC 2 (na `e5cf133b…`): przypadek 1 z `copyShellWithoutEllipsis(newRoot())` zamiast `SHELL_DIR`: kod 1, komunikat zawiera `text-overflow of the title: clip` (`4.18-dev-ac2-red.log`); po `git checkout --` kod 0 (`4.18-dev-ac2-green.log`); `git status` czysty.
- AC 3 (na `e5cf133b…`): `layoutProblems` bez sprawdzenia `overflow`: kod 1; czerwone przypadek kopii bez wielokropka i przypadek oceny układu (`4.18-dev-ac3-red.log`); po `git checkout --` kod 0 (`4.18-dev-ac3-green.log`).
- AC 4 (na `e5cf133b…`): `web/shell/dist` przeniesiony, `-t "long title"`: kod 1, oba przypadki z Edge `failed` z `index.html of the built Shell not found: …\web\shell\dist\index.html; run \`npm run build:shell\` in web/`; 3 przypadki bez Edge pominięte przez filtr `-t` (`4.18-dev-ac4-red.log`); `dist` przywrócony.
- Mutacja po przeglądzie (na `82716bd8…`): sprawdzenie samego prefiksu w `shellFileFor` (bez `+ sep`): kod 1 (`4.18-dev-mut-prefix.log`); `harness.ts` przywrócony, `git status` czysty.
- Bieg 1: `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=…\4.18-dev-edge.vitest.json"` na `e5cf133b…`: kod 0, 9 plików, 106 passed, 0 czerwonych, 102 s (`4.18-dev-test-1.log`). `node ../tools/l3-fixture-cases.mjs`: kod 0, te same liczby co baza dla 19 plików, bez `L3 FIXTURE-UNKNOWN` (`4.18-dev-l3cases.log`).
- Bieg 2: `npm test -- --reporter=json …` na `e5cf133b…`: kod 0, 2477 passed, 0 failed, 17 s, bez `shell-long-title.edge.test.ts` w raporcie (`4.18-dev-test-2.log`, `4.18-dev-npmtest.vitest.json`). `npm run typecheck`: kod 0 (`4.18-dev-typecheck.log`).
- `tools/check-shell-long-title.ps1 -SelfTest`: `SELFTEST PASS: 18 cases`, kod 0 (`4.18-dev-selftest.log`).
- Bieg 3: bramka `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.18-dev` na `e5cf133b…`: kod 0, 1161 s, `GATE PASS`; `npm-build-shell` 2,7 s; `npm-test-edge` 103,8 s (4.17: 95,8 s, przyrost +8,0 s); `DOTNET passed=6367 failed=0 skipped=0 desktopExcluded=110`; `RUNNER vitest-edge passed=106 failed=0 skipped=0`; `MAP covered=2 live-only=252 gap=31`; `EDGE version=158.0.4370.61` (`4.18-dev-test-3.log`). Czerwonych testów: 0 (`MoonlightAppModeLoopTests` nie padł).
- Bieg 4: bramka `… -Ref 4.18-dev-2` na `82716bd8…` (po poprawkach przeglądu, ostatni commit kodu): kod 0, 1163 s, `GATE PASS`; `npm-build-shell` 2,8 s; `npm-test-edge` 103,6 s (przyrost wobec 4.17: +7,8 s); te same linie `RUNNER` i `DOTNET`; 0 czerwonych (`4.18-dev-test-4.log`).
- Po biegach: procesy `msedge.exe` z `ms-l3-edge-*`: 0; foldery `ms-l3-shell-*` w folderze tymczasowym: 0.
- `git diff --stat 14eb1a85… HEAD`: `web/page/edge/harness.ts`, `web/page/edge/shell-long-title.edge.test.ts` i ten plan. Brak `deferred-work.md` (brak nowych DW).

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `14eb1a853f0be85a65fe5ef772f2d81dc7c21970`, 2026-12-11.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem (harness, nowy plik testu, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, Vitest i bramki, bez TBD.
- Sondy 1 i 2 na bazie w headless Edge (skrypt Node poza repo, tryb `fixture` klienta `tools/cdp.mjs`; `git status` czysty): zbudowany Shell przez `Fetch.fulfillRequest` pod `https://shell.l3.invalid` z fałszywym mostem daje dwa kafle i pomiary jak w `check-shell-long-title.ps1` (0 problemów); kopia arkusza bez `text-overflow:ellipsis` w `.tile__title` daje `textOverflow` `clip`. Shell da się zmierzyć bez hosta: wyjście `live-only` z ticketu nie jest potrzebne.
- Test bazowy: `npm run test:edge` kod 0 (101 passed, 97,7 s, `4.18-plan-test-1.log`). Kod produktu bez zmian.
- Czas bramki: szacunek ok. +5 s (`npm-test-edge`: 2 starty Edge); bez dodatkowego budowania (krok `npm-build-shell` jest przed `npm-test-edge`); pomiar robi dev.
- Zamknięcie pozycji mapy (zapis w planie; mapę zmienia ticket 14): `check-shell-long-title#all` = przypadek 1 (Design Notes).
- Brak tekstu AD (do `Open`, Winston, bez zmiany AD): AD-19 nie opisuje L3 na zbudowanym Shellu (Shell przez `Fetch` pod adresem pomocniczym, fałszywy `window.chrome.webview` przez `Page.addScriptToEvaluateOnNewDocument`, bez bundla strony, okno z `stage.ts`).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.

### Etap dev (bmad-build-auto, route `full`, review `thorough`), ran on ALDER, 2026-12-11

Status: built.

- Zmiana: `openShell` w harnessie L3 (Shell z `web/shell/dist` przez `Fetch.fulfillRequest` pod `https://shell.l3.invalid`, okno 1920×1080 skala 1, most testu, bez bundla strony) i nowy plik `shell-long-title.edge.test.ts` (5 przypadków: 2 z Edge, 3 bez) z pomiarami `check-shell-long-title.ps1`. Pozycja `check-shell-long-title#all` zamknięta przypadkiem 1 (zapis w planie; mapę zmienia ticket 14).
- Pliki: `web/page/edge/harness.ts` (+ `SHELL_*`, `readShellIndex`, `shellFileFor`, `openShell`; `dropInitScript` i `navigateAndLoad` wyjęte z `openFixture` bez zmiany zachowania); `web/page/edge/shell-long-title.edge.test.ts` (nowy); ten plan.
- Przegląd (4 soczewki: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 22 uwagi — high 0, medium 0, low 19, false 3. Poprawki (patch, 6 wierszy, 4 zmiany): `Font` i `Image` w liście nieodrzuconych żądań; guard na kafle o innych nazwach; komentarz tabeli przypadków; folder-sąsiad o wspólnym prefiksie w przypadku 4 (mutacja daje czerwień). Odrzucone `low` (13 wierszy) i `false` (3 wiersze) z powodami w `## Review Triage Log`. Odroczone: brak.
- Weryfikacja: komendy, kody wyjścia i commity w `## Verification`. AC 1–7 spełnione: 106 testów edge (101 + 5), `skipped=0`; AC 2–4 mutacje czerwone i zielone po cofnięciu; `npm test` bez nowego pliku; `typecheck` kod 0; dwie bramki `GATE PASS` (1161 s i 1163 s).
- Czas bramki dodany przez ticket: `npm-test-edge` 103,6 s wobec 95,8 s w 4.17: +7,8 s (dwa starty Edge); bez dodatkowego budowania (`npm-build-shell` 2,8 s już jest w bramce); cała bramka 1163 s.
- Ryzyka resztkowe: pomiary zależą od fontu i wersji Edge (porównanie kafli między sobą, bez literałów); negatyw zależy od formatu zbudowanego arkusza (zła liczba trafień = czerwony przypadek z nazwą reguły); animacja nieskończona w Shellu kończyłaby gotowość błędem po 15 s (głośno, nie ukryte); nikt nie miesza `openFixture` i `openShell` w jednym biegu (nadpisanie okna zostaje po `openShell`).
- Open (Winston): AD-19 nie opisuje L3 na zbudowanym Shellu (Shell przez `Fetch` pod adresem pomocniczym, fałszywy `window.chrome.webview`, bez bundla strony, okno z `stage.ts`); bez zmiany architektury.