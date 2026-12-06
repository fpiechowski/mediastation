---
title: 'Tracer: harness L3 startuje Edge i podaje fixture przez Fetch'
type: feature
ticket: '3'
created: '2026-12-06'
status: built
baseline_revision: 'd0bfa82292a5fdf8fdda16d33a416b7dad6f4f95'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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
- [x] `tools/cdp.mjs` -- eksport `selectPageTarget(targets)`: nie tablica → wyjątek; spośród `type === 'page'` pierwszy z `url === 'about:blank'`, inaczej pierwszy, którego `url` nie zaczyna się od `edge://` ani `devtools://`; brak takiego → wyjątek z liczbą celów. Komentarz nad funkcją zapisuje regułę DW-409 i to, że moduł PowerShell dostaje tę samą regułę w tickecie 6. Poprawić komentarz nagłówka (Code Map). -- verify (3), AD-19 „jedna funkcja w `tools/cdp.mjs`”.
- [x] `tools/cdp.d.mts` -- `CdpTarget` i deklaracja `selectPageTarget`. -- typy dla harnessu.
- [x] `tools/cdp.test.mjs` -- testy wyboru celu: wiersze „Wybór celu” I/O Matrix (lista z `edge://sync-confirmation-dialog/`, `about:blank`, `devtools://` → `about:blank`; `https://…` przed `about:blank` → `about:blank`; bez `about:blank` → pierwsza `page` spoza `edge://`/`devtools://`; `[]`, same cele nie-`page`, same `edge://`/`devtools://`, nie tablica → wyjątek). -- verify (3).
- [x] `web/page/edge/harness.ts` -- pomocnik L3 według Always: `findEdge(candidates?)`, `launchEdge({ edgePath?, tempRoot?, portFileTimeoutMs?, targetTimeoutMs? })` zwraca bieg z `cdp`, `args`, `port`, `profileDir`, `runDir`, `version`, `pid`, zapisem żądań (adres, typ zasobu, `sessionId`, decyzja), zapisem zamkniętych celów z czekaniem na zdarzenie (`waitTargetClosed(id)`), listą błędów, `openFixture({ driver, file, url?, edit? })` (zwraca podaną treść; czeka na `Page.loadEventFired`; błąd `Page.navigate` (`errorText`) to wyjątek) i `close()`; eksport `edgeProcessesOf(dir)` (`powershell.exe -NoProfile -NonInteractive`, `Get-CimInstance Win32_Process` dla `msedge.exe`, filtr linii poleceń po katalogu bez wielkości liter, `MainWindowHandle` z `Get-Process`, wynik JSON `[{ pid, window }]`; katalog przez zmienną środowiska procesu potomnego). Katalog biegu: `mkdtemp(join(tempRoot ?? tmpdir(), 'ms-l3-edge-'))`, profil w jego podkatalogu `profile`. Komentarz nagłówka: L3, AD-19, plik poza `tsc` (brak `@types/node`). Domyślne limity: plik portu 30 s, cel 15 s, ładowanie 15 s, wyjście procesu 10 s, procesy profilu 15 s. -- verify (1), (2), (4), (5), (6).
- [x] `web/page/edge/harness.edge.test.ts` -- przypadki I/O Matrix poza „Wybór celu”: (a) fixture `browse.html` z doklejonym `<img>` na origin serwisu i dwoma `<iframe>` (origin serwisu i obcy): adres, liczba `[data-uia]`, decyzje żądań, `img`, pusta lista błędów, wersja, bez okna; po `close()`: `edgeProcessesOf(runDir)` puste, katalog biegu nie istnieje; (b) nowa strona przez `Target.createTarget` zamknięta; (c) brak `msedge.exe` przez `edgePath` i przez `findEdge` z listą nieistniejących kandydatów; (d) port 0 w `args`; `portFileTimeoutMs: 1` odrzucony, potem brak procesów i pusty `tempRoot`; (e) `edgePath = process.execPath` odrzucony z kodem wyjścia. Każdy bieg Edge ma `close()` w `finally`/`afterEach`. -- verify (1), (2), (4), (5), (6).
- [x] `web/vitest.edge.config.ts` -- `defineConfig({ server: { fs: { allow: ['.', '../tools'] } }, test: { environment: 'node', include: ['**/*.edge.test.ts'], fileParallelism: false, testTimeout: 60_000, hookTimeout: 60_000 } })`; komentarz: L3 (AD-19), pliki po kolei, limity wyższe niż 5 s i 10 s. -- AD-19 „Uruchomienie”.
- [x] `web/vitest.config.ts` -- `exclude: [...configDefaults.exclude, '**/*.edge.test.ts']` z komentarzem (L3 tylko przez `npm run test:edge`). -- verify (7).
- [x] `web/package.json` -- `"test:edge": "npm run build:page && vitest run --config vitest.edge.config.ts"`. -- verify (1).
- [x] `web/tsconfig.json` -- `exclude` dostaje `page/edge` i `page/**/*.edge.test.ts`. -- verify (7) (`npm run typecheck`).

**Acceptance Criteria:**
- Given ALDER z Edge 158 i `web/node_modules` po `npm ci`, when w `web/` biegnie `npm run test:edge`, then kod 0, każdy test `passed`, 0 `skipped`/`todo`, a wyjście ma linię pasującą do `^EDGE version=\d+(\.\d+)+$` (na ALDER `EDGE version=158.0.4370.61`).
- Given ten sam bieg, when patrzę na jego wynik, then przypadek fixture'u przeszedł z asercją „każdy `msedge.exe` biegu ma `MainWindowHandle` = 0” i z asercją decyzji `fail` dla `<img src>` na origin serwisu, a po biegu `powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='msedge.exe'\" | Where-Object CommandLine -like '*ms-l3-edge-*'"` nie zwraca nic.
- Given gałąź z całą zmianą, when w `web/` biegnie `npm test`, then kod 0, a wyjście nie wymienia żadnego pliku `*.edge.test.ts`.
- Given `npm run contracts` po `npm ci`, when biegnie `npm run typecheck`, then kod 0.
- Given gałąź z całą zmianą, when biegnie `node --test tools/*.test.mjs`, then kod 0, `fail 0`, `skipped 0`, a `tools/cdp.test.mjs` ma przypadki wyboru celu z I/O Matrix.
- Given gałąź z całą zmianą, when biegnie `git grep -nE "remote-debugging-port=[1-9]|\.skip\(|skipIf|todo\(" -- web/page/edge`, then brak trafień.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.3`, then `GATE PASS` (w tym `PASS dotnet-test` z filtrem `Category!=Desktop`, `PASS npm-test`, `PASS npm-typecheck`, `PASS selftests`).

## Implementation Notes

- Dev 4.3 (2026-12-06, ALDER B760 Pro RS/D4): zadania wykonane w kolejności planu; kod w commicie `08f114c71907363ef67a6cbe560c8cbf3a7ec45c`. Baza `d0bfa82292a5fdf8fdda16d33a416b7dad6f4f95` (jest przodkiem HEAD).
- `tools/cdp.mjs`: `selectPageTarget` (komentarz zapisuje regułę DW-409 i odsyła do ticketu 6), poprawiony komentarz nagłówka. `tools/cdp.d.mts`: `CdpTarget`, `selectPageTarget`. `tools/cdp.test.mjs`: 3 testy L4 (wiersze „Wybór celu” macierzy), razem 24.
- `web/page/edge/harness.ts` (poza `tsc`): `findEdge`, `edgeCandidates`, `edgeArguments`, `edgeProcessesOf`, `launchEdge` (bieg: `cdp`, `args`, `port`, `profileDir`, `runDir`, `version`, `pid`, `requests`, `closedTargets`, `children`, `errors`, `openFixture`, `waitTargetClosed`, `close`). Zgodnie z planem: `Fetch.enable` `*` pierwsze po otwarciu klienta, potem `Target.setDiscoverTargets`, `Target.setAutoAttach` (`waitForDebuggerOnStart`, `flatten`), `Page.enable`, `Browser.getVersion`; linia `EDGE version=<x>` przez `console.log`.
- `web/page/edge/harness.edge.test.ts`: 7 przypadków (fixture z `<img>` i dwiema ramkami; port 0 i flagi; cel potomny, którego `Fetch.enable` zawodzi; nowa strona; brak `msedge.exe`; limit `DevToolsActivePort`; wyjście procesu przed plikiem).
- `web/vitest.edge.config.ts`, `web/vitest.config.ts` (`exclude`), `web/package.json` (`test:edge`), `web/tsconfig.json` (`exclude`).
- Odstępstwa od szkicu planu, wszystkie w obrębie jego decyzji: (1) `web/vitest.edge.config.ts` ma `reporters: ['verbose']`, bo domyślny reporter nie wypisuje stdout przechodzących testów, a linia `EDGE version=<x>` musi być w wyjściu (AC 1); (2) sprzątanie bez otwartej bramy (`Browser.close` nie poszło) nie czeka limitu wyjścia procesu, tylko od razu `taskkill /T /F` (test limitu `DevToolsActivePort` trwał 10,5 s, po zmianie 0,5 s); (3) `closedTargets` dostaje `targetId` przed odpowiedzią `Target.closeTarget`, bo `Target.targetDestroyed` może przyjść pierwszy.
- Zaskoczenie (Edge 158, ALDER): sesja dedykowanego workera nie ma domeny `Fetch` (`'Fetch.enable' wasn't found`). Zgodnie z planem (cel bez `Fetch` nie jest wznawiany, błąd na liście) worker zostaje wstrzymany na zawsze, a jego żądania nie wychodzą. To pozwoliło pokryć wiersz „Cel potomny” z błędem prawdziwym testem (plan zakładał, że się nie da). Fixture'y nie mają dziś skryptów, więc nic nie tworzy workera; luka dla AD-19 idzie do `Open` uchwytu.
- Przegląd (thorough, 4 soczewki) dał poprawki: limity czasu na każdym wywołaniu startu i na `Cdp.open`, `/json/list` i `edgeProcessesOf`; błąd listy procesów nie omija `rmSync`; test limitu `DevToolsActivePort` sprawdza brak procesów i brak `cleanup failed`; test sprawdza kolejność kroków w sesji ramki (`Fetch.enable`, `Target.setAutoAttach`, `Runtime.runIfWaitingForDebugger`); usunięta asercja, która zawsze przechodziła.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass
- verdicts: 31 findings — high 0, medium 3, low 16, false 12, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind 1: popup otwarty przez stronę nie ma `Fetch` przed zamknięciem — fixture'y nie mają skryptu (bundle to ticket 4), a zamykanie nowych stron to reguła AD-19; poprawka dodałaby nowy mechanizm.
  - `[low]` `[reject]` Blind 2: WebSocket, DNS i ruch własny Edge omijają `Fetch` — poprawka to nowa flaga Edge albo proxy, a intencja zakazuje flag poza AD-1.
  - `[low]` `[patch]` Blind 3: pętla „każde inne żądanie ma decyzję `fail`” zawsze przechodzi (`decision` ma dwie wartości) — usunięta; asercje na `fulfilled` (1) i na adresach `<img>` i ramek zostały. Reszta (`naturalWidth` także przy innym błędzie, żądania po `settle()`) odrzucona jako niska.
  - `[low]` `[reject]` Blind 4: duży test, test wyjścia procesu opiera się na odrzuceniu flagi przez Node, test 1 ms zależy od tempa Edge — wiersze macierzy tego wymagają; Edge pisze plik po ok. 250 ms, więc 1 ms nie jest chwiejne.
  - `[low]` `[patch]` Blind 5: `edgeProcessesOf` bez limitu czasu — dodany `timeout: 60_000` w `execFileSync` (razem z Edge 3).
  - `[low]` `[reject]` Blind 6: padnięty bieg zostawia Edge i katalog; `mkdirSync` przed `try` — plan wymaga sprzątania po błędzie startu i testu, nie po przerwaniu procesu vitest; haki procesu to nowy mechanizm.
  - `[false]` `[reject]` Blind 7: `any` i brak typów — decyzja planu (auto) „poza `tsc`”, udokumentowana w Design Notes; ticket wymaga `typecheck` zielonego i jest.
  - `[false]` `[reject]` Blind 8: `test:edge` nie jest w bramce — krok bramki to ticket 8 (lista „Never”); `build:page` w skrypcie jest wymaganiem ticketu; Windows-only to założenie projektu.
  - `[low]` `[reject]` Blind 9: `selectPageTarget` pomija `chrome://` i wielkość liter, brak testów dla wpisów bez `url` — reguła DW-409 jest podana w tickecie wprost (`edge://`, `devtools://`); niska szansa na spotkanie w użyciu.
  - `[false]` `[reject]` Blind 10: reguła w JS i PowerShell może się rozjechać — moduł PowerShell to ticket 6 z osobnym zakresem; komentarz nad funkcją to zapisuje.
  - `[low]` `[reject]` Blind 11: brak walidacji limitów, `console.log` w bibliotece, `server.fs.allow` zależne od katalogu — `console.log` to wymóg ticketu (linia `EDGE version`), `npm run test:edge` zawsze biegnie w `web/`.
  - `[medium]` `[patch]` Edge 1: wywołania startu (`Cdp.open`, bramka `Fetch.enable`, `setDiscoverTargets`, `setAutoAttach`, `Page.enable`, `Browser.getVersion`) i `/json/list` bez limitu czasu — zatrzymany Edge wiesza start, a `catch` ze sprzątaniem nie wchodzi; dodane `timeoutMs`, `AbortSignal.timeout` i wyścig z czasomierzem dla `Cdp.open`.
  - `[low]` `[reject]` Edge 2: `mkdtempSync`, `mkdirSync`, `spawn` rzucają przed `try` — katalog zostaje tylko przy błędzie systemu plików na `mkdirSync`; poprawka bez realnego przypadku.
  - `[low]` `[patch]` Edge 3: błąd `edgeProcessesOf` w sprzątaniu omija `rmSync` — `try/catch`, błąd na liście problemów, katalog usuwany dalej.
  - `[medium]` `[patch]` Edge 4: `settle()` i wywołania śledzone (`fulfillRequest`, `failRequest`, kroki celu potomnego) bez limitu — ta sama przyczyna co Edge 1; każde ma `timeoutMs` (limit ładowania).
  - `[low]` `[reject]` Edge 5: adres fixture'u z fragmentem lub bez normalizacji nie pasuje do `request.url` — adresy idą z `manifest.json` (znormalizowane); adres podany przez test to jego odpowiedzialność.
  - `[false]` `[reject]` Edge 6: ramka z adresem fixture'u dostałaby `fulfill` drugi raz — to reguła z planu (`Document` bez `sessionId` pod adresem fixture'u); test, który to zrobi, robi to świadomie.
  - `[low]` `[patch]` Edge 7: `closedTargets` wypełniane po odpowiedzi `closeTarget`, a `Target.targetDestroyed` może przyjść pierwszy — `targetId` zapisywany przed wysłaniem.
  - `[false]` `[reject]` Edge 8: cel potomny z błędem `Fetch.enable` wstrzymuje ładowanie do limitu — to zapisane zachowanie (cel nie jest wznawiany, błąd na liście); Edge i tak jest zamykany w sprzątaniu.
  - `[low]` `[reject]` Edge 9: inne schematy (`chrome://`, `edge-extension://`) nie są wykluczone z wyboru celu — jak Blind 9, reguła DW-409 z ticketu.
  - `[medium]` `[patch]` Gap 1: gałąź „cel potomny” (`Fetch.enable` przed `Runtime.runIfWaitingForDebugger`) nie ma testu — przypadek (a) sprawdza kolejność kroków w sesji ramek (`children`), osobny test na prawdziwym Edge (worker bez domeny `Fetch`) sprawdza gałąź błędu: cel niewznowiony, błąd na liście.
  - `[low]` `[patch]` Gap 2: test limitu `DevToolsActivePort` nie sprawdza procesów — dodane `edgeProcessesOf(root)` puste i brak `cleanup failed` w komunikacie.
  - `[low]` `[reject]` Gap other 1: decyzja zapisana przed wynikiem `failRequest` — błąd wysyłki trafia na `errors`, a przypadek (a) wymaga pustej listy.
  - `[false]` `[reject]` Gap other 2: `run-gates.ps1` ma tylko miejsce na `test:edge` — krok bramki to ticket 8, poza intencją.
  - `[false]` `[reject]` Gap other 3: inne miejsca wybierają cel własną regułą — moduł PowerShell i inne skrypty to ticket 6.
  - `[low]` `[reject]` Intent 1: asercja `naturalWidth === 0` pasuje do każdego błędu ładowania — dowodem decyzji `fail` jest zapis `Fetch.requestPaused`; asercja obrazu to druga warstwa (jak Blind 3).
  - `[false]` `[reject]` Intent 2: dodatki ponad jeden przypadek (cele potomne, zamykanie stron) — plan (decyzja (auto)) i Always intencji je wymagają.
  - `[false]` `[reject]` Intent 3: typecheck zielony przez wyłączenie harnessu — decyzja planu (auto), jak `bundle.test.ts`.
  - `[false]` `[reject]` Intent 4: AD-19 mówi też o arkuszu `layout.css` przez `fulfillRequest`, harness ma tylko dokument — `layout.css` jest na liście „Never” ticketu (ticket 4); luka tekstu AD idzie do Winstona.
  - `[false]` `[reject]` Intent 5: linia wersji zależy od reportera verbose — `vitest.edge.config.ts` go ustawia (odstępstwo (1) w Implementation Notes).
  - `[false]` `[reject]` Intent 6: brak okna sprawdzany na poziomie procesu, nie foregroundu — decyzja planu (auto): proces bez okna najwyższego poziomu nie ma foregroundu.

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

**Record (dev, ALDER B760 Pro RS/D4, 2026-12-06; logi w `%TEMP%\mediastation-briefs\`; commit kodu `08f114c71907363ef67a6cbe560c8cbf3a7ec45c`, o ile nie zapisano inaczej):**
- `npm ci` w `web/`: kod 0 (log `4.3-dev-npmci.log`). `npm run contracts`: kod 0 (`4.3-dev-contracts.log`).
- Przed poprawkami przeglądu (drzewo robocze nad `d0bfa82`): `node --test tools/*.test.mjs` kod 0, 63 testy, 0 fail, 0 skipped, 0 todo (`4.3-dev-node-test.log`); `npm test` kod 0, 63 pliki, 2457 testów, 0 plików `edge.test` (`4.3-dev-test-1.log`); `npm run typecheck` kod 0 (`4.3-dev-typecheck.log`); `npm run test:edge` kod 0, 6 testów (`4.3-dev-edge-1.log`, `4.3-dev-edge-2.log`); `tools/run-gates.ps1 -Ref 4.3` `GATE PASS` (`4.3-dev-gate-1.log`).
- Po poprawkach przeglądu: `node --test tools/*.test.mjs` kod 0, 63/63, 0 fail, 0 skipped, 0 todo (`4.3-dev-node-test-2.log`); `npm test` kod 0, 63 pliki, 2457 testów, `grep -c "edge.test"` = 0 (`4.3-dev-test-2.log`); `npm run typecheck` kod 0 (`4.3-dev-typecheck-2.log`).
- `npm run test:edge` po poprawkach: bieg `4.3-dev-edge-3.log` kod 1 (jeden czerwony test: „gives a child target its own Fetch gate before it runs, and fails the requests it makes”, bo worker nie ma domeny `Fetch`; test przepisany na gałąź błędu), potem `4.3-dev-edge-4.log`, `-5.log`, `-6.log` kod 0, 7 testów każdy, 0 skipped, czas 5,7–5,9 s (z 14,7 s przed skróceniem sprzątania bez bramy), linia `EDGE version=158.0.4370.61` w każdym.
- `powershell … Get-CimInstance Win32_Process … -like '*ms-l3-edge-*'` po biegach: `0`. `grep -rnE "remote-debugging-port=[1-9]|\.skip\(|skipIf|todo\(|import\.meta\.env|NODE_ENV" web/page/edge web/vitest.edge.config.ts`: kod 1, brak trafień (`git grep` nie widzi plików nieśledzonych, dlatego `grep -r` przed commitem).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.3` na `08f114c`: `GATE PASS` kod 0 (`4.3-dev-gate-2.log`): `PASS dotnet-test` (6295 passed, 0 failed, 110 Desktop wykluczonych), `PASS npm-test` (2456), `PASS npm-typecheck`, `PASS selftests`, `RUNNER node passed=63`.
- Czerwone testy w biegach końcowych: brak. Jedyny czerwony test całej pracy to ten z `4.3-dev-edge-3.log` (wyżej), naprawiony.

**Live (not-applicable: live checks off):**
- Brak pozycji żywych w tym tickecie: headless Edge na fixture'ach to L3, nie żywy check (AD-18, AD-19). Edge z oknem, konto Netflix i `tools/check-*`: `not-applicable`, powód `live checks off`.

## Independent review

Review 4.3 (bmad-review, pełny przegląd bez wskazanych soczewek: adversarial, edge-case-hunter, verification-gap), 2026-12-06, ran on ALDER (B760 Pro RS/D4, Windows 11 Home). Diff `d0bfa82..80952c6` bez `_bmad-output`; plan jako claims tylko dla edge-case-hunter. Baza `d0bfa82` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0). Soczewka edge-case-hunter padła raz na limicie użycia i biegła ponownie po resecie.

**Triage (A = adversarial, E = edge-case-hunter, VG = verification-gap; uwagi o tym samym miejscu podane razem):**
- `[patch]` A1, A2, E1, E13 (część): `Cdp.open` w wyścigu z czasomierzem zostawiał spóźniony klient; `Cdp.open` nie kończył się, gdy gniazdo zamknęło się przed `open`. `Cdp.open(url, mode, options, { timeoutMs })` w `tools/cdp.mjs` odrzuca po limicie i prosi gniazdo o zamknięcie; zdarzenie `close` przed `open` też odrzuca. Harness używa limitu zamiast wyścigu. Typ w `tools/cdp.d.mts`. Testy L4: cichy serwer → odrzucenie po 200 ms; zerwane połączenie → odrzucenie.
- `[patch]` A3: błąd `Get-CimInstance` dawał `[]`, czyli „brak procesów”. Skrypt `edgeProcessesOf` ma `$ErrorActionPreference = 'Stop'` i `-ErrorAction Stop`.
- `[patch]` A4, A5, A15, E6, E7: pętla listy procesów w `shutdown` kończyła się na pierwszym błędzie listy, zgłaszała nieaktualne pid i zabijała zbłąkane procesy tylko raz. Teraz błąd listy to stan nieznany i lista jest ponawiana do terminu; od połowy limitu każde przejście zabija procesy z listy, w terminie jeszcze raz; gdy lista nigdy nie odpowiedziała, `killTree` procesu głównego przed `rmSync`.
- `[patch]` A6 (część): `taskkill` ma `timeout: 10_000`. Reszta (asynchroniczne `execFile`) w DW-NEW-4.3-1.
- `[patch]` A9: `settle()` czekał bez górnego limitu; ma limit `loadTimeoutMs` i wyjątek z liczbą wywołań bez odpowiedzi.
- `[patch]` A11, E3: jedno żądanie `/json/list` mogło zużyć cały limit; sygnał ma tylko czas do terminu.
- `[patch]` E2: wyjście Edge w czasie czekania na `/json/list` teraz kończy start od razu z kodem wyjścia.
- `[patch]` E4: błąd odczytu `DevToolsActivePort` w trakcie zapisu jest ponawiany, nie kończy startu.
- `[patch]` A13, E11: nieudany `Page.navigate` zostawiał czekającego na `Page.loadEventFired` i jego czasomierz; teraz oba są usuwane.
- `[patch]` A14: `waitTargetClosed` usuwa czekającego po limicie i kończy się błędem od razu, gdy gniazdo CDP się zamknie.
- `[patch]` A16: błąd startu z błędem sprzątania ma `cause`.
- `[patch]` A21, E5, E14: limity nie były sprawdzane (NaN nie wygasa). `launchEdge` odrzuca limit, który nie jest liczbą dodatnią, przed startem Edge; nowy test L3.
- `[patch]` E9: `killTree` nie dostaje `undefined`, gdy `spawn` zawiódł.
- `[patch]` E10: `edgeProcessesOf('')` pasowałby do każdego `msedge.exe` i sprzątanie by je zabiło; pusty katalog to wyjątek, test L3.
- `[defer]` A6 (reszta), A7, E8 → DW-NEW-4.3-1: najgorszy przypadek sprzątania przekracza `hookTimeout` 60 s, a wywołania synchroniczne blokują pętlę zdarzeń. Na ALDER sprzątanie trwa poniżej 1 s.
- `[defer]` VG2, VG3, VG4 → DW-NEW-4.3-2: ścieżki błędów (wywołanie bez odpowiedzi, błąd listy procesów, `Browser.close` bez wyjścia) nie mają testu; prawdziwy Edge w nie nie wchodzi, a test wymaga szwu w harnessie.
- `[patch]` VG1: limit `Cdp.open` ma teraz test L4 (wyżej).
- `[reject]` VG5: krok bramki `npm-test-edge` to ticket 8 (lista „Never”).
- `[reject]` A8: `Browser.close` na sesji strony działa: pomiar Design Notes (wyjście 0 po 618 ms) i każdy bieg L3 poniżej 2 s.
- `[reject]` A10: reguła DW-409 jest dana w tickecie wprost (`edge://`, `devtools://`); jak Blind 9 i Edge 9 w Review Triage Log.
- `[reject]` A12: nowe flagi Edge są wbrew AD-1; jak Blind 2.
- `[reject]` A17: intencja wymaga zapisu każdego błędu wysyłki; trzy biegi L3 bez błędów, ryzyko nie jest zaobserwowane.
- `[reject]` A18: pętla sprawdzania stanu z krótką przerwą jest dozwolona (Always); zmiana zachowania Edge to czerwony test z jasnym komunikatem (`expect(worker).toBeDefined()`), luka workera już jest w `Open` dla Winstona.
- `[reject]` A19: harness poza `tsc` to decyzja planu (auto); `@types/node` to nowa zależność.
- `[reject]` A20: moduł PowerShell to ticket 6.
- `[reject]` E12: adres fixture'u z `manifest.json`; adres podany przez test to jego odpowiedzialność (jak Edge 5).
- `[reject]` E13 (reszta): `run.cdp.evaluate` wołają testy, ograniczone `testTimeout` vitest; komentarz o limicie dotyczy wywołań startu i śledzonych.

**Weryfikacja (ALDER, 2026-12-06; logi w `%TEMP%\mediastation-briefs\`):**
- `node --test tools/*.test.mjs`: kod 0, 65 testów, 65 pass, 0 fail, 0 skipped, 0 todo (`4.3-review-test-1.log`). Pierwsza wersja testu cichego serwera czekała na zamknięcie gniazda po stronie serwera i wisiała (undici nie zrywa TCP w stanie CONNECTING); bieg przerwany, asercja usunięta, komentarze mówią „prosi gniazdo o zamknięcie”.
- `npm run test:edge` (headless Edge na fixture'ach, AD-18/AD-19): trzy biegi, kod 0, 8 testów `passed` każdy, 0 skipped, linia `EDGE version=158.0.4370.61` (`4.3-review-test-2.log`, `-3.log`, `-4.log`; 6,1 s, 11,9 s, 5,6 s). W biegu `-3` pierwszy test trwał 8,1 s: proces Edge żył do zabicia w połowie limitu listy (7,5 s); ten sam warunek był przed poprawką, sprzątanie przeszło (DW-NEW-4.3-1).
- `Get-CimInstance … -like '*ms-l3-edge-*'` po biegach: `0`.
- `npm run typecheck`: kod 0 (`4.3-review-typecheck.log`). `npm test`: kod 0, 63 pliki, 2457 testów, 0 trafień `edge.test` (`4.3-review-test-5.log`).
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.3-review` na drzewie z poprawkami: kod 0, `GATE PASS` (`4.3-review-merge-gate.log`): `PASS dotnet-test` (3738 passed, 0 failed), `PASS npm-test` (2456), `PASS npm-typecheck`, `PASS selftests`, `RUNNER node passed=65`, czerwonych kroków i testów brak. `tools/run-gates.ps1` bez zmian, więc bez `-SelfTest` bramki.
- Live: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built (etap dev, bmad-build-auto `4.3 full`, ALDER B760 Pro RS/D4, 2026-12-06). Poniżej najpierw wynik etapu dev, potem — bez zmian — wynik etapu plan.

- Zmiana: `selectPageTarget` w `tools/cdp.mjs` (reguła DW-409) z typami i 3 testami L4; harness L3 `web/page/edge/harness.ts` (headless Edge z flagami AD-1 bez `--kiosk`, port 0 z `DevToolsActivePort`, klient `fixture`, `Fetch` na stronie i w celach potomnych, zamykanie nowych stron, linia `EDGE version=<x>`, sprzątanie także po błędzie); 7 przypadków L3 w `harness.edge.test.ts`; `npm run test:edge`; `npm test` i `tsc` omijają pliki L3.
- Pliki: `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs` (wybór celu); `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts`, `web/vitest.edge.config.ts` (nowe); `web/vitest.config.ts`, `web/package.json`, `web/tsconfig.json` (`exclude`, skrypt). Commit kodu `08f114c71907363ef67a6cbe560c8cbf3a7ec45c`.
- Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): 31 uwag — high 0, medium 3, low 16, false 12. Poprawione (patch): 2 wpisy `medium` (limity czasu na wywołaniach startu i śledzonych; test gałęzi „cel potomny”) i 5 uwag `low` (tautologiczna asercja, limit `edgeProcessesOf`, błąd listy procesów w sprzątaniu, kolejność `closedTargets`, test limitu `DevToolsActivePort`). Odroczone (defer): brak, `deferred: []`, bez wpisu w `deferred-work.md`. Odrzucone: 16 `low`/`false` z powodami w Review Triage Log (m.in. brak popupów i ruchu poza `Fetch`: nowa flaga Edge byłaby wbrew AD-1; krok bramki, moduł PowerShell, `layout.css`: tickety 4, 6, 8).
- `followup_review_recommended: true`: poprawki `medium` (2 wpisy) weszły po przeglądzie i nie miały drugiego przeglądu; ryzyko niezweryfikowane niezależnie: nowe limity czasu (`Cdp.open` w wyścigu z czasomierzem, `timeoutMs` na wywołaniach śledzonych) i obsługa błędu listy procesów w `shutdown`. Testy L3 przeszły 3 razy z rzędu (7/7), bramka `GATE PASS` na `08f114c`.
- Weryfikacja: komendy, kody wyjścia, commity i ścieżki logów w `## Verification` (Record, dev). Pozycje żywe: `not-applicable`, powód `live checks off`.
- Pozostałe ryzyko: dedykowany worker w stronie zostaje wstrzymany na zawsze (Edge 158 nie ma w jego sesji domeny `Fetch`); fixture'y nie mają skryptów, więc dziś nic go nie tworzy. Gdy bundle (ticket 4) zacznie tworzyć workery, harness nie poda im bramki. Sprzątanie nie obejmuje przerwania procesu vitest (Ctrl-C, crash): katalog `ms-l3-edge-*` i Edge mogą zostać.
- Open dla Winstona (AD): (1) AD-19 nie mówi, jak harness obsługuje cele potomne (OOPIF, workery) i nowe strony; decyzja planu: auto-attach z `Fetch.enable` w sesji celu przed `Runtime.runIfWaitingForDebugger`, zamykanie nowych stron `page`. (2) AD-19/AD-20 nie definiują `<x>` w `EDGE version=<x>`; decyzja planu: liczba po ostatnim `/` w `product`. (3) Nowe: dedykowany worker nie ma `Fetch` w swojej sesji na Edge 158, więc AD-19 „każde żądanie wstrzymane” nie da się spełnić dla workerów tym mechanizmem; AD powinien wskazać obsługę (np. zakaz workerów w fixture'ach L3 albo ich odłączenie). (4) AD-19 wymienia arkusz `layout.css` obok dokumentu; harness podaje tylko dokument (ticket 4). (5) Tekst AD-19 `cdp.d.ts` zamiast `cdp.d.mts` (z 4.2).

---

Wynik etapu plan (bez zmian): Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `d0bfa82292a5fdf8fdda16d33a416b7dad6f4f95`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development” (zadania z plikami, kolejność według zależności, AC w Given/When/Then na `npm run test:edge`, `npm test`, `typecheck`, `node --test` i bramce, bez TBD).
- Ticket sprawdzony wobec AD-19, AD-20 i AD-22 na master: zgodny. AD nie mówi, jak harness obsługuje cele potomne i nowe strony ani czym jest `<x>` w `EDGE version=<x>`; plan rozstrzyga oba punkty jako `(auto)` w Design Notes.
- Pomiar sondą headless Edge na ALDER (Design Notes) potwierdził start z portem 0, `Fetch` dla `<img>`, ramek i `favicon.ico` w sesji strony, zamykanie nowego celu i sprzątanie poniżej 1 s.
- Testy bazowe: `node --test tools/*.test.mjs` kod 0, 60/60, log `4.3-plan-test-1.log`. Kod produktu bez zmian.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak.
