---
title: 'Tracer: harness L3 startuje Edge i podaje fixture przez Fetch'
type: feature
ticket: '3'
created: '2026-12-06'
status: ready-for-dev
baseline_revision: 'd0bfa82292a5fdf8fdda16d33a416b7dad6f4f95'
route: full
route_source: pinned
risk: high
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

**Problem:** Warstwa L3 (AD-19) nie ma harnessu: nic nie startuje headless Edge na profilu tymczasowym z portem 0, nic nie podaje fixture'u przez `Fetch` pod originem serwisu i nic nie wybiera celu `page` regułą DW-409. Bez tego tickety 4–11 nie mają na czym pisać przypadków L3.

**Approach:** Dodać funkcję wyboru celu `selectPageTarget` do `tools/cdp.mjs` (z testem L4), pomocnik harnessu `web/page/edge/harness.ts` (start Edge, `DevToolsActivePort`, klient `fixture`, `Fetch` dla strony i celów potomnych, zamykanie nowych stron, linia `EDGE version=<x>`, sprzątanie), pierwszy plik `web/page/edge/harness.edge.test.ts` i własną konfigurację `npm run test:edge`; `npm test` i `tsc` omijają pliki L3.

## Boundaries & Constraints

**Always:**
- Edge: `msedge.exe` z flagami AD-1 bez `--kiosk` plus `--headless=new`, dokładnie: `--headless=new`, `--user-data-dir=<katalog biegu>\profile`, `--remote-debugging-port=0`, `--no-first-run`, `--no-default-browser-check`, `--autoplay-policy=no-user-gesture-required`, potem `about:blank`. Żadnej innej flagi (zakaz `--remote-allow-origins` i flag Playwrighta, AD-1).
- Port tylko z pliku `DevToolsActivePort` profilu (linia 1: port, linia 2: ścieżka przeglądarki). Żadnego stałego portu w kodzie harnessu.
- Ścieżka Edge: opcja `edgePath`, a bez niej pierwsza istniejąca z `%ProgramFiles(x86)%`, `%ProgramFiles%`, `%LOCALAPPDATA%` + `Microsoft\Edge\Application\msedge.exe` (jak `check-checks-module.ps1:1618-1620`). Brak pliku to wyjątek z nazwą ścieżki: test pada (FAIL), nigdy pominięcie.
- Klient to `Cdp.open(<webSocketDebuggerUrl celu>, 'fixture')` z `tools/cdp.mjs`. Pierwsze polecenie to `Fetch.enable { patterns: [{ urlPattern: '*' }] }`, przed `Page.navigate`. Słuchacze `Fetch.requestPaused`, `Target.*` i `Page.loadEventFired` są zarejestrowani przed poleceniem, na które czekają.
- Każde wstrzymane żądanie (`Fetch.requestPaused`, w każdej sesji) dostaje decyzję: `Fetch.fulfillRequest` tylko dla żądania typu `Document` bez `sessionId` (sesja strony) pod adresem podanego fixture'u; każde inne `Fetch.failRequest` z `errorReason: 'BlockedByClient'`, w sesji zdarzenia. Harness zapisuje każde żądanie z decyzją (`fulfill` / `fail`) i każdy błąd wysyłki.
- Nowe cele: po bramie harness wysyła `Target.setDiscoverTargets { discover: true }` i `Target.setAutoAttach { autoAttach: true, waitForDebuggerOnStart: true, flatten: true }`. Cel `page`, którego nie było na liście celów w chwili wyboru i który nie jest wybraną stroną, dostaje `Target.closeTarget`. Cel potomny dołączony przez auto-attach dostaje w swojej sesji najpierw `Fetch.enable` z tym samym wzorcem i `Target.setAutoAttach` z tymi samymi parametrami, a dopiero potem `Runtime.runIfWaitingForDebugger`. Gdy jego `Fetch.enable` zawiedzie, cel nie jest wznawiany, a błąd idzie na listę błędów harnessu.
- Adres fixture'u: `startUrl` z `web/page/drivers/<driver>/manifest.json` (Netflix: `https://www.netflix.com/browse`), chyba że wołający poda inny adres. Treść: plik z `web/page/drivers/<driver>/fixtures/`, opcjonalnie zmieniona funkcją wołającego (test dokleja `<img>` i `<iframe>`).
- Wersja: `Browser.getVersion` po bramie; `<x>` to część `product` po ostatnim `/` (na ALDER `Edg/158.0.4370.61` → `158.0.4370.61`). Harness wypisuje jedną linię `EDGE version=<x>` na start Edge przez `console.log`.
- Czekanie tylko na zdarzenie albo stan (plik `DevToolsActivePort`, lista `/json/list`, `Page.loadEventFired`, zdarzenie `exit` procesu, lista procesów profilu), każde z górnym limitem; żadnego stałego `sleep` jako warunku (DW-463). Sprawdzanie stanu w pętli z krótką przerwą wolno.
- Sprzątanie (`close()`, idempotentne, także po każdym błędzie startu): `Browser.close` (gdy klient i brama są otwarte), czekanie na `exit` procesu, gdy nie wyszedł w limicie `taskkill /PID <pid> /T /F`, potem czekanie, aż żaden `msedge.exe` z katalogiem biegu w linii poleceń nie żyje, potem `rmSync` katalogu biegu (`recursive`, `force`, `maxRetries`). Proces, który zostaje, albo katalog, który zostaje, to wyjątek (FAIL).
- Konfiguracja edge to zwykły obiekt (`defineConfig({...})`), bez funkcji z `mode` / `command`, a żaden nowy plik nie ma `import.meta.env` ani `process.env.NODE_ENV`, także w komentarzu (`ConfigurationPlaceGuardTests`, AD-20).
- Bez nowej zależności npm (Node 24: `WebSocket`, `fetch`, `node:child_process`, `node:fs`).

**Never:**
- Wstrzyknięcie bundla, `Runtime.addBinding`, komunikaty hosta, `host-literals.json`, `layout.css`, `screens.json`, `Input.*` (ticket 4). Zmiana reguły klawiszy w `cdp.mjs` (zostaje sprawdzanie po `params.code`, decyzja 4.2).
- Krok bramki `npm-test-edge`, zmiany `tools/run-gates.ps1`, `Invoke-EdgeStep`, `RunGatesScriptTests`, `ci.yml`, reporter JSON i inwentarz `vitest-edge` (ticket 8). Wpis DW-410.
- Funkcja wyboru celu w `MediaStation.Checks.psm1` i przypadki `fetch-interceptor-live` (ticket 6). Zmiana `tools/coverage-map.json`.
- Edge z oknem, tryby `account-read` / `account-manual`, konto Netflix, żywy check `tools/check-*`, aplikacja MediaStation.
- `it.skip`, `skipIf`, `ctx.skip()` ani pominięcie po warunku środowiska w pliku `*.edge.test.ts`.
- Nowa flaga Edge (np. `--disable-extensions`): lista flag to AD-1.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Fixture pod originem serwisu | `browse.html` Netflixa z doklejonym `<img src="https://www.netflix.com/…">` i dwoma `<iframe>` (`https://www.netflix.com/…`, origin obcy) | `location.href` = `https://www.netflix.com/browse`; liczba `[data-uia]` w DOM = liczba `data-uia=` w podanej treści; jedno żądanie `fulfill` (dokument fixture'u); każde inne (`Image`, `Document` ramek, `favicon.ico`) `fail`; lista błędów pusta | brak |
| `<img src>` na origin serwisu | jak wyżej | zdarzenie `Fetch.requestPaused` dla adresu obrazka zapisane z decyzją `fail`; w DOM `img.complete` i `naturalWidth === 0` | brak |
| Nowa strona | test wysyła `Target.createTarget { url: 'about:blank' }` przez klienta harnessu | harness zamyka cel; zapis zamkniętych celów ma jego `targetId`; `/json/list` go nie ma | brak |
| Cel potomny | ramka z auto-attach (`waitingForDebugger: true`) | `Fetch.enable` w sesji celu przed `Runtime.runIfWaitingForDebugger` | `Fetch.enable` zawodzi: cel nie wznowiony, błąd na liście błędów |
| Wersja | po bramie | linia `EDGE version=<x>`, `<x>` pasuje do `^\d+(\.\d+)+$` | `Browser.getVersion` zawodzi: start zawodzi, sprzątanie |
| Bez okna | Edge działa | każdy `msedge.exe` z katalogiem biegu ma `MainWindowHandle` = 0, a jest ich co najmniej jeden | brak |
| Brak `msedge.exe` | `edgePath` = nieistniejąca ścieżka; lista kandydatów bez istniejącego pliku | start odrzucony wyjątkiem z nazwą ścieżki; proces nie startuje; katalog biegu nie zostaje | test oczekuje wyjątku (FAIL harnessu, nie pominięcie) |
| Port 0 | każdy start | argumenty mają `--remote-debugging-port=0` i żadnego innego `--remote-debugging-port=` | brak |
| `DevToolsActivePort` po limicie | `portFileTimeoutMs: 1` | start odrzucony wyjątkiem z `DevToolsActivePort`; po nim żaden `msedge.exe` z katalogu biegu nie żyje, katalog `tempRoot` jest pusty | sprzątanie w ścieżce błędu |
| Proces kończy się przed plikiem | `edgePath` = `process.execPath` (node odrzuca flagę `--headless=new` i wychodzi) | start odrzucony wyjątkiem z kodem wyjścia i `DevToolsActivePort` | sprzątanie |
| Wybór celu (L4) | lista: `edge://sync-confirmation-dialog/` (`page`), `about:blank` (`page`), `devtools://…` (`page`), `background_page`, `service_worker` | wynik: cel `about:blank` | — |
| Wybór celu bez `about:blank` | `page` `edge://…`, `page` `https://…`, `page` `devtools://…` | pierwsza `page` spoza `edge://` i `devtools://` | — |
| Wybór celu bez strony | `[]`; tylko `background_page` / `service_worker`; tylko `page` `edge://` i `devtools://`; nie tablica | — | wyjątek |

</intent-contract>

## Code Map

- `tools/cdp.mjs` -- klient `Cdp` z trybami (`fixture`, `account-manual`; ticket 4.2). Brama `fixture` przyjmuje najpierw tylko `Fetch.enable` ze wzorcem `*`; po bramie przepuszcza `Target.*`, `Page.*`, `Browser.*`, `Fetch.*` (bez `Fetch.disable`) i `Runtime.*` poza `Runtime.enable`. `Fetch.enable` z `sessionId` wychodzi, ale bramy nie otwiera (to droga dla celów potomnych). Zdarzenia z `sessionId` celu potomnego idą do słuchacza jako drugi argument. Dodać tu `selectPageTarget` (eksport) z komentarzem reguły; w komentarzu nagłówka (linie 12–15) „its own work (ticket 3)” zastąpić wskazaniem na `web/page/edge/harness.ts`.
- `tools/cdp.d.mts` -- typy dla `web/`; dodać `CdpTarget` (`id`, `type`, `url`, `webSocketDebuggerUrl?`) i `selectPageTarget(targets: readonly CdpTarget[]): CdpTarget`. Nazwa pliku zostaje `.d.mts` (Design Notes 4.2; tekst AD-19 poprawia Winston).
- `tools/cdp.test.mjs` -- 21 testów `node --test` (4.2); dopisać tu przypadki wyboru celu. Krok bramki `selftests` bierze `tools/*.test.mjs` sam (`tools/run-all-check-selftests.ps1:148`).
- `web/page/drivers/netflix/manifest.json` -- `startUrl: https://www.netflix.com/browse`. `web/page/drivers/netflix/fixtures/browse.html` -- 3835 B, bez `<script>`, `<img>`, `<link>`, `<iframe>`; ma `data-uia`. Tylko do odczytu.
- `web/vitest.config.ts` -- `include: ['shell/src/**/*.test.{ts,tsx}', 'page/**/*.test.ts', 'contracts/*.test.ts']`, więc bez wykluczenia złapałby `*.edge.test.ts`. Dodać `exclude: [...configDefaults.exclude, '**/*.edge.test.ts']` (`configDefaults` z `vitest/config`).
- `web/package.json` -- skrypty; `build:page` = `node scripts/build-page.mjs`. Dodać `test:edge`.
- `web/tsconfig.json` -- `include` obejmuje `page`, `types: ["vite/client"]`, bez `@types/node` (nie ma go w `package-lock.json`). Pliki z API Node stoją w `exclude` (wzór: `page/runtime/bundle.test.ts`, komentarz w jego nagłówku). Dodać `page/edge` i `page/**/*.edge.test.ts` do `exclude`.
- `tools/check-checks-module.ps1:1615-1645` -- dzisiejszy start Edge headless w PowerShell (port 9228, filtr celu DW-409). Tylko wzór kandydatów ścieżki Edge; nie zmieniać (ticket 6).
- `tests/MediaStation.Core.Tests/ConfigurationPlaceGuardTests.cs` -- skanuje `.ts/.mjs/...` w `web/` i `tools/`; łapie `import.meta.env.*` i `process.env.NODE_ENV` także w komentarzu (linia 221). `process.env.<inna>` wolno (linia 243).
- `tests/MediaStation.Core.Tests/BrowserHostTests.Cdp.cs:521-535` -- strażnik: `web/package.json` bez słowa `playwright`.
- `tools/run-gates.ps1:991` (`Invoke-EdgeStep`), `:205` (`$vitestStepRunners` z `npm-test-edge`), `RunGatesScriptTests.cs:43-53,192-196` -- stan sprzed L3; ticket 8 je zmienia. Tu nie ruszać: bramka po tym tickecie dalej nie uruchamia `test:edge`.
- Nie zmieniać: `src/` (C#), `tools/run-gates.ps1`, `tools/coverage-map.json`, `tools/MediaStation.Checks.psm1`, `tools/netflix-probe-common.mjs`, fixture'y.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/cdp.mjs` -- eksport `selectPageTarget(targets)`: nie tablica → wyjątek; spośród `type === 'page'` pierwszy z `url === 'about:blank'`, inaczej pierwszy, którego `url` nie zaczyna się od `edge://` ani `devtools://`; brak takiego → wyjątek z liczbą celów. Komentarz nad funkcją zapisuje regułę DW-409 i to, że moduł PowerShell dostaje tę samą regułę w tickecie 6. Poprawić komentarz nagłówka (Code Map). -- verify (3), AD-19 „jedna funkcja w `tools/cdp.mjs`”.
- [ ] `tools/cdp.d.mts` -- `CdpTarget` i deklaracja `selectPageTarget`. -- typy dla harnessu.
- [ ] `tools/cdp.test.mjs` -- testy wyboru celu: wiersze „Wybór celu” I/O Matrix (lista z `edge://sync-confirmation-dialog/`, `about:blank`, `devtools://` → `about:blank`; `https://…` przed `about:blank` → `about:blank`; bez `about:blank` → pierwsza `page` spoza `edge://`/`devtools://`; `[]`, same cele nie-`page`, same `edge://`/`devtools://`, nie tablica → wyjątek). -- verify (3).
- [ ] `web/page/edge/harness.ts` -- pomocnik L3 według Always: `findEdge(candidates?)`, `launchEdge({ edgePath?, tempRoot?, portFileTimeoutMs?, targetTimeoutMs? })` zwraca bieg z `cdp`, `args`, `port`, `profileDir`, `runDir`, `version`, `pid`, zapisem żądań (adres, typ zasobu, `sessionId`, decyzja), zapisem zamkniętych celów z czekaniem na zdarzenie (`waitTargetClosed(id)`), listą błędów, `openFixture({ driver, file, url?, edit? })` (zwraca podaną treść; czeka na `Page.loadEventFired`; błąd `Page.navigate` (`errorText`) to wyjątek) i `close()`; eksport `edgeProcessesOf(dir)` (`powershell.exe -NoProfile -NonInteractive`, `Get-CimInstance Win32_Process` dla `msedge.exe`, filtr linii poleceń po katalogu bez wielkości liter, `MainWindowHandle` z `Get-Process`, wynik JSON `[{ pid, window }]`; katalog przez zmienną środowiska procesu potomnego). Katalog biegu: `mkdtemp(join(tempRoot ?? tmpdir(), 'ms-l3-edge-'))`, profil w jego podkatalogu `profile`. Komentarz nagłówka: L3, AD-19, plik poza `tsc` (brak `@types/node`). Domyślne limity: plik portu 30 s, cel 15 s, ładowanie 15 s, wyjście procesu 10 s, procesy profilu 15 s. -- verify (1), (2), (4), (5), (6).
- [ ] `web/page/edge/harness.edge.test.ts` -- przypadki I/O Matrix poza „Wybór celu”: (a) fixture `browse.html` z doklejonym `<img>` na origin serwisu i dwoma `<iframe>` (origin serwisu i obcy): adres, liczba `[data-uia]`, decyzje żądań, `img`, pusta lista błędów, wersja, bez okna; po `close()`: `edgeProcessesOf(runDir)` puste, katalog biegu nie istnieje; (b) nowa strona przez `Target.createTarget` zamknięta; (c) brak `msedge.exe` przez `edgePath` i przez `findEdge` z listą nieistniejących kandydatów; (d) port 0 w `args`; `portFileTimeoutMs: 1` odrzucony, potem brak procesów i pusty `tempRoot`; (e) `edgePath = process.execPath` odrzucony z kodem wyjścia. Każdy bieg Edge ma `close()` w `finally`/`afterEach`. -- verify (1), (2), (4), (5), (6).
- [ ] `web/vitest.edge.config.ts` -- `defineConfig({ server: { fs: { allow: ['.', '../tools'] } }, test: { environment: 'node', include: ['**/*.edge.test.ts'], fileParallelism: false, testTimeout: 60_000, hookTimeout: 60_000 } })`; komentarz: L3 (AD-19), pliki po kolei, limity wyższe niż 5 s i 10 s. -- AD-19 „Uruchomienie”.
- [ ] `web/vitest.config.ts` -- `exclude: [...configDefaults.exclude, '**/*.edge.test.ts']` z komentarzem (L3 tylko przez `npm run test:edge`). -- verify (7).
- [ ] `web/package.json` -- `"test:edge": "npm run build:page && vitest run --config vitest.edge.config.ts"`. -- verify (1).
- [ ] `web/tsconfig.json` -- `exclude` dostaje `page/edge` i `page/**/*.edge.test.ts`. -- verify (7) (`npm run typecheck`).

**Acceptance Criteria:**
- Given ALDER z Edge 158 i `web/node_modules` po `npm ci`, when w `web/` biegnie `npm run test:edge`, then kod 0, każdy test `passed`, 0 `skipped`/`todo`, a wyjście ma linię pasującą do `^EDGE version=\d+(\.\d+)+$` (na ALDER `EDGE version=158.0.4370.61`).
- Given ten sam bieg, when patrzę na jego wynik, then przypadek fixture'u przeszedł z asercją „każdy `msedge.exe` biegu ma `MainWindowHandle` = 0” i z asercją decyzji `fail` dla `<img src>` na origin serwisu, a po biegu `powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | Where-Object CommandLine -like '*ms-l3-edge-*'"` nie zwraca nic.
- Given gałąź z całą zmianą, when w `web/` biegnie `npm test`, then kod 0, a wyjście nie wymienia żadnego pliku `*.edge.test.ts`.
- Given `npm run contracts` po `npm ci`, when biegnie `npm run typecheck`, then kod 0.
- Given gałąź z całą zmianą, when biegnie `node --test tools/*.test.mjs`, then kod 0, `fail 0`, `skipped 0`, a `tools/cdp.test.mjs` ma przypadki wyboru celu z I/O Matrix.
- Given gałąź z całą zmianą, when biegnie `git grep -nE "remote-debugging-port=[1-9]|\.skip\(|skipIf|todo\(" -- web/page/edge`, then brak trafień.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.3`, then `GATE PASS` (w tym `PASS dotnet-test` z filtrem `Category!=Desktop`, `PASS npm-test`, `PASS npm-typecheck`, `PASS selftests`).

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Pomiar (Plan 4.3, 2026-12-06, ALDER B760 Pro RS/D4, Edge `Edg/158.0.4370.61`, sonda poza repo `%TEMP%\mediastation-briefs\4.3-plan-probe\probe.mjs`, log `probe-1.log`; flagi i kolejność jak w Always, klient `Cdp` w trybie `fixture`): plik `DevToolsActivePort` po 257 ms; `/json/list` miał cztery `background_page` wbudowanych rozszerzeń Edge i jedną `page` `about:blank` (na tej wersji bez `edge://sync-confirmation-dialog/` z DW-409, Edge `.45`; funkcja obsługuje oba stany). `Browser.getVersion.product` = `Edg/158.0.4370.61`. Po `Fetch.enable` na stronie: dokument `https://www.netflix.com/browse` (`Document`) `fulfill`; `<img>` netflix (`Image`), oba `<iframe>` (`Document`, także origin obcy) i `https://www.netflix.com/favicon.ico` (`Other`) przyszły w sesji strony (bez `sessionId`) i dostały `fail`; `img.complete = true`, `naturalWidth = 0`. Obie ramki przyszły też jako cele `iframe` przez auto-attach z `waitingForDebugger: true`; `Fetch.enable` w ich sesjach bez błędu. `Target.createTarget` + `Target.closeTarget` → `success: true`, zdarzenie `Target.targetDestroyed`. W czasie biegu 15 procesów `msedge.exe` z katalogiem w linii poleceń, każdy `MainWindowHandle` = 0. `Browser.close` → `exit` 0 po 618 ms, zero procesów po 924 ms, katalog usunięty; cały bieg 2,6 s.
- Decision (2026-12-06 (auto), Plan 4.3): obsługa wstrzymanych żądań, zamykanie nowych stron i `Fetch` w celach potomnych leżą w harnessie, nie w `cdp.mjs`: komentarz klienta z 4.2 mówi, że klient trzyma tylko bramę i klawisze. To zamyka otwarte punkty 4.2 (ryzyko resztkowe 1). Zamykamy tylko cele `page` spoza migawki z chwili wyboru: wbudowane rozszerzenia Edge (`background_page`, `service_worker`) to ruch własny przeglądarki, poza regułą AD-19.
- Decision (2026-12-06 (auto), Plan 4.3): `<x>` w `EDGE version=<x>` to numer wersji z `product` po ostatnim `/`, bez prefiksu `Edg`. AD-19/AD-20 nie mówią, czym jest `<x>`; ticket 8 przepisuje linię bez zmian.
- Decision (2026-12-06 (auto), Plan 4.3): harness i pliki `*.edge.test.ts` są poza `tsc` (`exclude`), jak `bundle.test.ts`: potrzebują API Node, a `@types/node` to nowa zależność. Vitest i tak je transpiluje.
- Decision (2026-12-06 (auto), Plan 4.3): „bez okna i bez foregroundu” (verify 1) sprawdza test: każdy proces `msedge.exe` z katalogiem biegu ma `MainWindowHandle` = 0. Proces bez okna najwyższego poziomu nie może mieć foregroundu.
- Decision (2026-12-06 (auto), Plan 4.3): wiersz „Cel potomny” z błędem `Fetch.enable` nie ma testu automatycznego: na prawdziwym Edge nie da się go wywołać, a test z atrapą sprawdzałby własny kod. Zabezpieczenie: cel bez `Fetch` nie jest wznawiany, a lista błędów musi być pusta w przypadku (a).
- Reguła klawiszy: harness w tym tickecie nie wysyła `Input.*`; `cdp.mjs` dalej sprawdza klawisz po `params.code` (Design Notes 4.2), bez zmiany.
- Szkic obsługi żądania:
  ```ts
  cdp.on('Fetch.requestPaused', (p, sessionId) => {
    const fulfil = sessionId === undefined && p.resourceType === 'Document' && p.request.url === fixture?.url;
    record(p, sessionId, fulfil ? 'fulfill' : 'fail');
    const call = fulfil ? cdp.send('Fetch.fulfillRequest', { requestId: p.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: 'text/html; charset=utf-8' }], body: base64(fixture.body) })
                        : cdp.send('Fetch.failRequest', { requestId: p.requestId, errorReason: 'BlockedByClient' }, { sessionId });
    call.catch((e) => errors.push(String(e)));
  });
  ```

## Verification

**Commands:**
- `node --test tools/cdp.test.mjs` -- expected: kod 0, `fail 0`, `skipped 0`, przypadki wyboru celu obecne.
- `node --test tools/*.test.mjs` -- expected: kod 0, `fail 0`, `skipped 0`, `todo 0` (baza: 60 testów).
- `npm ci` w `web/` (worktree nie ma `web/node_modules`), potem `npm run contracts` i `npm run typecheck` -- expected: kod 0.
- `npm test` w `web/` -- expected: kod 0; `grep -c "edge.test" <log>` = 0.
- `npm run test:edge` w `web/` -- expected: kod 0, linia `EDGE version=`, 0 `skipped`; zapisać czas biegu (podstawa decyzji ticketu 8).
- Po `npm run test:edge`: `powershell -NoProfile -Command "@(Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | Where-Object CommandLine -like '*ms-l3-edge-*').Count"` -- expected: `0`.
- `git grep -nE "remote-debugging-port=[1-9]|\.skip\(|skipIf|todo\(" -- web/page/edge` -- expected: kod 1, brak trafień.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.3` -- expected: `GATE PASS`, kod 0; bramka sama biegnie `dotnet test MediaStation.slnx --filter "Category!=Desktop"` raz (krok `dotnet-test`), więc osobnego `dotnet test` nie ma. Linii `EDGE` w raporcie bramki jeszcze nie ma (krok L3 to ticket 8).
- Każdy pełny bieg testów: całe wyjście do pliku logu według reguły briefu etapu; ścieżkę, kod wyjścia, commit i nazwę każdego czerwonego testu zapisać w planie.

**Record (plan, ALDER B760 Pro RS/D4, 2026-12-06, baza `d0bfa82292a5fdf8fdda16d33a416b7dad6f4f95`):**
- `node --test tools/*.test.mjs`: kod 0; 60 testów, 60 pass, 0 fail, 0 skipped, 0 todo; całe wyjście `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.3-plan-test-1.log`. Brak czerwonych testów.
- Sonda headless Edge (poza repo, nie test): wynik w Design Notes, log `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.3-plan-probe\probe-1.log`.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: headless Edge na fixture'ach to L3, nie żywy check (AD-18, AD-19). Edge z oknem, konto Netflix i `tools/check-*`: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `d0bfa82292a5fdf8fdda16d33a416b7dad6f4f95`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development” (zadania z plikami, kolejność według zależności, AC w Given/When/Then na `npm run test:edge`, `npm test`, `typecheck`, `node --test` i bramce, bez TBD).
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 na master: zgodny. AD nie mówi, jak harness obsługuje cele potomne i nowe strony ani czym jest `<x>` w `EDGE version=<x>`; plan rozstrzyga oba punkty jako `(auto)` w Design Notes.
- Pomiar sondą headless Edge na ALDER (Design Notes) potwierdził start z portem 0, `Fetch` dla `<img>`, ramek i `favicon.ico` w sesji strony, zamykanie nowego celu i sprzątanie poniżej 1 s.
- Testy bazowe: `node --test tools/*.test.mjs` kod 0, 60/60, log `4.3-plan-test-1.log`. Kod produktu bez zmian.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak.
