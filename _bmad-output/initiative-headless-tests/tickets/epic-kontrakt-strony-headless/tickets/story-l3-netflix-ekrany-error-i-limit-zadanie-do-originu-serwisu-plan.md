---
title: 'L3 Netflix: ekrany error i limit, żądanie do originu serwisu'
type: feature
ticket: '11'
created: '2026-12-10'
status: built
baseline_revision: '49bf1289b17c29a2c403187199351a8c80baaf3c'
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

**Problem:** `error.html` i `limit.html` drivera Netflixa nie mają przypadku L3 w prawdziwym Edge (`l3-fixture-cases.mjs`: `executed=0` dla obu; pozostałe 17 plików ma ≥ 2). Pozycje mapy `check-netflix-screens#7` (error i przeładowanie) i `check-netflix-dpad#12` (ring na głównej akcji ekranu `error`) mają status `gap` z właścicielem tej epiki. Nic nie sprawdza, że żądanie `<img src>` pod originem serwisu kończy się w harnessie `Fetch.failRequest` (a nie `fulfillRequest` ani `continueRequest`), ani że każdy z 19 plików `fixtures/*.html` ma przypadek L3 (Done when 2 i 6, R9).

**Approach:** Nowy plik `web/page/edge/netflix-errors.edge.test.ts`: przypadki `error` (z przeładowaniem na `/watch/1` i bez niego pod nieznanym adresem) i `limit`, przypadek `failRequest` z dziennikiem poleceń `Fetch.*` i przypadek z błędną regułą w pamięci. `fixtureCase` dostaje `meta.fixtures` już przy deklaracji, więc kolektor Vitest (`collect-fixture-cases.mjs`, proces dziecka) zna pliki każdego przypadku bez uruchamiania go; nowy plik `fixture-coverage.edge.test.ts` porównuje je z `screens.json`.

## Boundaries & Constraints

**Always:**
- Każdy przypadek z Edge powstaje przez `fixtureSuite`/`fixtureCase` z listą plików, na których stoi; jeden start Edge na przypadek (`launchEdge` w przypadku, `close` w `afterEach`, jak w `netflix-detail.edge.test.ts`); każdy przypadek kończy `expect(run.errors).toEqual([])`.
- Asercje tylko na zachowanie (AD-19): nazwa i `root` ekranu (równa wpisowi `screens.json`), selektor drivera z ringiem (`ERROR_ACTION` = `.error-page--content--buttons button`), `ringInWindow`, `scrollX === 0`, `id` elementu z ringiem, `target` z `actionResult`, `handled` z `backResult`, liczba kliknięć na celu, liczba `hello` i żądań `Document` adresu, znacznik `sessionStorage['ms-paused-reload']` (`path`, `pending`). Bez tekstu nagłówka (`limit` rozpoznaje driver po tekście; test tego nie powtarza), bez `aria-label`, bez stałych liczb elementów.
- Czekanie na zdarzenie albo stan z limitem, nigdy stały czas jako warunek (DW-463): `waitMessage` (drugi `hello`, drugi `screen`), `settle`, `act`, `back`, czekanie w stronie na ring (`ringWhenSet` jak w 4.10). Brak przeładowania sprawdza stan (znacznik `null`, jedno żądanie `Document`), nie odczekany czas.
- Bodźce w stronie (licznik kliknięć z `preventDefault`, bo główna akcja leży w `<a href="/">`) idą przez `run.cdp.evaluate` przed akcją, jak w 4.9, 4.10 i 4.16. Driver działa bez zmian.
- Błędna reguła (verify 2) istnieje tylko w pamięci przypadku: opakowanie `run.cdp.send` tego jednego biegu; żądanie, które przepuszcza, dostaje adres `https://l3-probe.invalid/...`, więc nic nie trafia do serwisu (AD-19, „Bez ruchu do serwisu”).
- Kolektor zbiera bez `MS_FIXTURE_DIR` (usuwa zmienną w env dziecka): sprawdza kontrakt repo, nie świeżego zrzutu.
- Pliki `.ts` i `.mjs` jak w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku. Pomocniki lokalne w stylu 4.10/4.16 (`start`, `screenOf`, `listedScreen`, `pageUrl`, `expectRing`, `key`, `ringWhenSet`, `clicksOn`), bez wspólnego modułu (ticket 15).

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts`, `web/page/edge/harness.ts`, `page-steps.ts`, istniejących plików `*.edge.test.ts`, `web/vitest.edge.config.ts`, `web/package.json`, plików C# w `tests/`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/l3-mutation.test.mjs`, `tools/l3-fixture-cases.mjs`, `ci.yml`.
- Zmiana drivera (`web/page/drivers/netflix/*.ts`), runtime, plików HTML fixture'ów, `layout.css` (główna akcja ma 40 × 40 z istniejącej reguły, sonda 1), `screens.json`.
- Zmiana `tools/coverage-map.json` (tylko ticket 14), architektury, starych wpisów DW. Wpis DW-410.
- Ruch do serwisu: `continueRequest` bez zmiany adresu, Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.
- Kolektor z `staticParse` domyślnym: statyczna analiza nie widzi `fixtureCase` (sonda 2a: 21 przypadków, 0 z `meta`).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `error.html`, ekran i przeładowanie | `/watch/1`, bez klawisza | pierwszy `screen` `{error, root:true}` = wpis `screens.json`; drugi `hello` i drugi `screen` `{error, root:true}`; 2 żądania `Document` `/watch/1` (`fulfill`); znacznik `{path:'/watch/1', pending:false}`; adres bez zmiany | — |
| `error.html` po przeładowaniu | `/watch/1`, po drugim `screen`: `left`, `right`, `up`, `down`; licznik kliknięć; `ok`; Back | ring na `ERROR_ACTION` w oknie; każda strzałka `target none`, ten sam `id`; `ok`: `screenAction`, 1 klik, ring zostaje; Back `{handled:false}`, ten sam `id`; na końcu 2 `hello` | — |
| `error.html`, nieznany adres | `/l3-unknown-path`; te same klawisze | `screen` `{error, root:true}`; znacznik `null`, 1 żądanie `Document`, 1 `hello`; ring, strzałki, OK i Back jak wyżej | — |
| `limit.html`, ekran | `/watch/1`, bez klawisza | `screen` `{limit, root:true}` = wpis `screens.json`; znacznik `null`, 1 żądanie `Document`, 1 `hello` | — |
| `limit.html`, klawisze | `/watch/1`; strzałki, licznik, `ok`, Back | ring na `ERROR_ACTION`; strzałki `none`; `ok` `screenAction`, 1 klik; Back `{handled:false}` | — |
| `<img src>` pod originem | `error.html` pod `/l3-unknown-path` z `<img src="https://www.netflix.com/l3-probe-image.png">` (`edit`) | ≥ 1 `Fetch.requestPaused` tego adresu; dla każdego `requestId` dokładnie `['Fetch.failRequest']` z `errorReason: 'BlockedByClient'`; obraz `complete`, `naturalWidth` 0 | — |
| Błędna reguła (verify 2) | to samo; `failRequest` pod originem serwisu wysłane jako `continueRequest` na `l3-probe.invalid` | sprawdzenie przypadku `failRequest` rzuca błąd z `Fetch.continueRequest`; `run.errors` puste | — |
| Pokrycie plików (verify 3) | kolektor na repo | każdy plik `screens.json` ma ≥ 1 przypadek; zbieranie bez błędów | dziecko ≠ 0 albo błąd zbierania: przypadek czerwony z wyjściem dziecka |
| Usunięty plik (verify 3) | lista przypadków w pamięci bez przypadków pliku X, dla każdego z plików listy | błąd z nazwą X (i tylko X) | — |

</intent-contract>

## Code Map

- `web/page/edge/netflix-detail.edge.test.ts` (4.10; tylko do odczytu) -- wzór pliku: komentarz nagłówka `:1-14`, `afterEach` `:65-73`, `listedScreen` `:76-81`, `pageUrl` `:88-90`, `start(file, url)` `:93-98`, `screenOf` `:101-103`, `nextScreen` `:106-109`, `expectRing` `:116-121`, `key` `:124-128`, `ringWhenSet` `:134-154`, `clicksOn`/`countClicks(name, selector, cancel)` `:173-190`.
- `web/page/edge/netflix-browsing.edge.test.ts:598-605` (tylko do odczytu) -- wzór przypadku bez Edge „screens.json gives each fixture of this file the screen that its cases expect”.
- `web/page/edge/harness.edge.test.ts:10,36-39,56-67` (tylko do odczytu) -- `SERVICE_IMAGE`, `withResources`, asercje `decision: 'fail'` i obrazu. Ten ticket idzie dalej: patrzy na polecenia CDP, nie na zapis harnessu.
- `web/page/edge/harness.ts` (bez zmian) -- słuchacz `Fetch.requestPaused` `:421-446` (zapis w `requests` przed `cdp.send`; `failRequest` z `BlockedByClient` dla wszystkiego poza dokumentem i arkuszem); `openFixture({ file, url, edit })` `:531-581`; `waitMessage` `:610-636`.
- `tools/cdp.mjs` (bez zmian) -- `on(method, fn)` dokłada słuchacza, słuchacze biegną w kolejności rejestracji, synchronicznie `:181,197-200`; `send` to metoda klasy `:283` (pole instancji `run.cdp.send` ją przesłania, także dla wywołań harnessu, bo harness trzyma ten sam obiekt); `evaluate` woła `this.send` `:327-331`.
- `web/page/edge/page-steps.ts` (bez zmian) -- `ringState(run, probe)`, `ringInWindow`, `act` (`result`, `target`, `ring`), `back` (`handled`), `messagesOf`.
- `web/page/edge/fixture-cases.ts` -- `fixtureCase` `:23-30` dziś ustawia `meta.fixtures` dopiero w ciele przypadku. Vitest 5.0.5 przyjmuje `it(title, { meta }, fn)` (`TestOptions.meta`, `node_modules/vitest/dist/chunks/config.d.*.d.ts`).
- `web/page/drivers/netflix/driver.ts` (tylko do odczytu) -- `ERROR_ACTION` `:59`, `ERROR` `:66`, `LIMIT` `:76`, `SCREENS.limit/error` (`root: true`) `:105-106`; `mainAction` `:358-370`; `soleTargets` `:373-384`; `onAction` na jedynych celach (strzałka: `focus.move`, OK: `click()` i `screenAction`) `:576-590`; `onScreen`: `reloadPaused` tylko dla `error` na `/watch/<id>` `:703-706`, ring na głównej akcji `:723-729`; `onBack`: ekran `root` → `false` `:775-777`.
- `web/page/runtime/paused-reload.ts` (tylko do odczytu) -- klucz `ms-paused-reload`, zapis `{path, at, pending:true}` przed `location.replace` `:36-47`; blokada 600 s; `takePausedReload` zużywa znacznik (`pending:false`) `:50-59`.
- `web/page/drivers/netflix/page-error.test.ts` (L2; tylko do odczytu) -- to samo zachowanie w jsdom; L3 nie powtarza prefiksu języka, błędu w trakcie odtwarzania, trzymania wideo, `pause`, blokady po 10 min i złego znacznika (patrz Design Notes).
- `web/vitest.edge.config.ts` (bez zmian) -- `include: ['**/*.edge.test.ts']`, `fileParallelism: false`; nowe pliki wchodzą same.
- `tools/l3-fixture-cases.mjs` (bez zmian) -- `executed` na plik z raportu JSON; dowód AC 1.
- `web/tsconfig.json` -- `page/edge` jest wyłączony z `tsc`, więc `.mjs` i `.ts` w tym folderze nie wchodzą do `typecheck`.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/fixture-cases.ts` -- `fixtureCase` przekazuje `{ meta: { fixtures: [...files] } }` jako opcje `it` przy deklaracji; linię `context.task.meta.fixtures = ...` w ciele usunąć, komentarz nagłówka i funkcji: pliki są w `meta` od deklaracji, więc raport JSON i kolektor znają je także dla przypadku, który padł albo nie biegł. -- verify (3); raport bez zmian dla 17 plików (AC 1).
- [x] `web/page/edge/collect-fixture-cases.mjs` -- nowy skrypt Node (uruchamiany w `web/`): usuwa `MS_FIXTURE_DIR` z `process.env`, `createVitest('test', { config: 'vitest.edge.config.ts', watch: false, reporters: [] })` z `vitest/node`, `collect(undefined, { staticParse: false })`, `close()` w `finally`; wypisuje na stdout jeden JSON `{ cases: [{ module, name, fixtures }], errors: [...] }` (`module` względem `web/`, `fixtures` z `test.meta().fixtures` albo `null`); kod 1 przy błędzie zbierania albo wyjątku. Komentarz nagłówka: po co, jak uruchomić, czemu bez `staticParse`. -- verify (3).
- [x] `web/page/edge/fixture-coverage.edge.test.ts` -- nowy plik bez Edge: funkcja `missingFixtureFiles(list, cases)` (pliki listy bez przypadku, w kolejności listy) i `expectEveryFileHasCase` z komunikatem `the L3 cases do not stand on: <pliki>`; przypadek „every fixture file of screens.json stands in at least one L3 case” (dziecko `process.execPath` z kolektorem, `cwd` = `web/`, bez powłoki, limit 120 s; asercje: kod 0, `errors` puste, `cases` niepuste, brak braków); przypadek „removing the cases of any one fixture file gives a failure that names that file” (dla każdego pliku listy: lista z kolektora bez przypadków, których `fixtures` zawiera ten plik, w pamięci; `expect(() => expectEveryFileHasCase(...)).toThrow(<plik>)` i brak innych plików w braku). Kolektor biegnie raz (`beforeAll` albo pierwszy przypadek z pamięcią wyniku). -- verify (3).
- [x] `web/page/edge/netflix-errors.edge.test.ts` -- nowy plik: przypadki z tabeli „Przypadki i pozycje mapy” (Design Notes), lokalne pomocniki w stylu 4.10, sonda `RingProbe` `{ selectors: { main: ERROR_ACTION } }`, licznik kliknięć z `preventDefault`, dziennik poleceń `Fetch.*` i błędna reguła z Design Notes; przypadek bez Edge „screens.json gives each fixture of this file the screen that its cases expect” (`error.html` → `error`, `limit.html` → `limit`); komentarz nagłówka pliku jak w 4.10 (co sprawdza, czego L2 nie powtarza, błędna reguła w pamięci). -- verify (1), (2).
- [x] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge`, przyrost bramki), liczby przypadków na plik, logi i czerwone testy w `## Verification`; zamknięcie pozycji mapy i przegląd verify (1)–(4) w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy przypadek `netflix-errors.edge.test.ts` i `fixture-coverage.edge.test.ts` ma `passed`, 0 `skipped`, a `node tools/l3-fixture-cases.mjs <plik>` daje `executed` ≥ 1 dla każdego z 19 plików (`error.html` ≥ 4, `limit.html` ≥ 2), te same liczby co na bazie dla 17 pozostałych plików i brak `L3 FIXTURE-UNKNOWN`.
- Given ta gałąź i kopia robocza z usuniętymi na czas biegu przypadkami `limit.html` w `netflix-errors.edge.test.ts` (zmiana cofnięta po biegu), when biegnie `npx vitest run --config vitest.edge.config.ts page/edge/fixture-coverage.edge.test.ts` w `web/`, then kod ≠ 0, a komunikat przypadku pokrycia zawiera `limit.html`.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.11` (dev albo bramka scalenia Epic Leada), then ostatnia linia `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`), linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` z `<n>` = 86 + liczba nowych przypadków (10 według Design Notes, czyli 96).
- Given ta gałąź, when czytamy `git diff --stat 49bf1289b17c29a2c403187199351a8c80baaf3c`, then zmienione są tylko `fixture-cases.ts`, `collect-fixture-cases.mjs`, `fixture-coverage.edge.test.ts`, `netflix-errors.edge.test.ts` i ten plan (plus `deferred-work.md`, gdy dev albo review doda wpis `DW-NEW-4.11-<k>`).

## Implementation Notes

Etap dev (bmad-build-auto, `4.11 full`), ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-10/11, baza `49bf1289b17c29a2c403187199351a8c80baaf3c` (`git merge-base --is-ancestor` kod 0).

**Pliki:**
- `web/page/edge/fixture-cases.ts`: `fixtureCase` daje `{ meta: { fixtures } }` jako opcje `it` przy deklaracji; linia w ciele przypadku usunięta; komentarz nagłówka przepisany.
- `web/page/edge/collect-fixture-cases.mjs` (nowy): `createVitest('test', { config, watch: false, reporters: [] })`, `collect(undefined, { staticParse: false })`, `MS_FIXTURE_DIR` usunięte z env, jedna linia JSON `{ cases, errors }` na stdout (zapis z wywołaniem zwrotnym przed wyjściem), kod 1 przy błędzie.
- `web/page/edge/fixture-coverage.edge.test.ts` (nowy, bez Edge): `missingFixtureFiles`, `expectEveryFileHasCase` (komunikat `the L3 cases do not stand on: <pliki>`), dziecko `execFile(process.execPath, [kolektor], { cwd: web })` raz na plik, 2 przypadki.
- `web/page/edge/netflix-errors.edge.test.ts` (nowy): 7 przypadków z Edge (`error.html` 5, `limit.html` 2) i 1 bez Edge (`screens.json`). Pomocniki lokalne w stylu 4.10/4.16, w tym `waitInPage` (czekanie w stronie na stan z limitem), `pausedMark`/`pausedMarkTaken`, `logCommands` (dziennik poleceń `Fetch.*` i błędna reguła w pamięci), `screenAfter` (ekran nowego dokumentu po drugim `hello`).

**Decyzje i niespodzianki:**
- Znacznik `ms-paused-reload` ma jeszcze pole `at` (czas zapisu). `pausedMark` zwraca tylko `path` i `pending`, a przypadek nie porównuje czasu. Test na pełnym obiekcie był czerwony przy pierwszym biegu (sonda 1 planu pokazała ten sam kształt bez `at` w opisie).
- Pierwsza wersja przypadku pokrycia miała przed `expectEveryFileHasCase` asercję `missingFixtureFiles(...) toEqual([])`, która pokazywała nazwę pliku tylko w różnicy asercji. Usunięta: czerwień niesie teraz komunikat `the L3 cases do not stand on: limit.html` (AC 2).
- Przypadki 4 i 5 używają jednej funkcji `expectOnlyFailRequest`; przypadek 5 sprawdza `toThrow(/Fetch\.continueRequest/)` i że wrapper rzeczywiście wysłał `continueRequest` na `https://l3-probe.invalid/...`. `run.errors` puste w obu.
- Poprawki po przeglądzie (4 wpisy `low`, commit `e34a5082`): `settle()` przed asercjami braku przeładowania; `screenAfter` (ekran po drugim `hello`, nie drugi `screen` z całej listy); limit przypadków pokrycia 135 s (dłuższy niż 120 s dziecka, bo config ma 60 s); zapis kolektora z wywołaniem zwrotnym przed `process.exit`. `nextScreen` usunięte (nieużywane).
- Pliki robocze nowych plików są w LF, a stare pliki repo w CRLF (autocrlf); edycja `fixture-cases.ts` zachowała CRLF. W bashu/PowerShellu edytowałem przez skrypt lub narzędzie Edit, zgodnie z AGENTS.md.
- Nie dodano wpisu DW (`DW-NEW-4.11-<k>`): sondy ani bieg nie znalazły błędu drivera ani znanego wpisu do odroczenia.

**Zamknięcie pozycji mapy** (zapis w planie; mapę zmienia ticket 14):
- `check-netflix-screens#7` (error i przeładowanie): przypadek 1 (`/watch/1`: jedno przeładowanie, drugi `hello` i `screen`, 2 żądania `Document`, znacznik `pending:false`) i przypadek 3 (nieznany adres: brak przeładowania).
- `check-netflix-dpad#12` (ring na głównej akcji `error`): przypadek 2 (po przeładowaniu na `/watch/1`) i przypadek 3 (nieznany adres).

**Przegląd verify:** (1) `npm run test:edge` zielone, 96 `passed`, 0 `skipped`, przypadki `error` (5), `limit` (2), `failRequest` (1). (2) przypadek 5: sprawdzenie z przypadku 4 rzuca z `Fetch.continueRequest`, `run.errors` puste. (3) AC 2 pokazany prawdziwym usunięciem zestawu `limit.html` w kopii roboczej (czerwień z `limit.html`, po cofnięciu zielone); na repo wszystkie 19 plików ma przypadek (`executed` ≥ 1). (4) `GATE PASS` (bieg 1 niżej).

**Audyt macierzy I/O:** wiersz 1 = przypadek 1, 2 = przypadek 2, 3 = przypadek 3, 4 i 5 = oba przypadki `limit.html`, 6 = przypadek `<img src>`, 7 = przypadek błędnej reguły, 8 = pierwszy przypadek pokrycia, 9 = drugi przypadek pokrycia. Każdy biegł i przeszedł (log `4.11-dev-test-3.log`: 96 `passed`, 0 `skipped`).

**Do `Open` (braki tekstu AD, bez zmiany AD):** (1) AD-19 nie mówi, że przypadek L3 może opakować `run.cdp.send` jednego biegu, żeby pokazać czerwień przy błędnej regule `Fetch`; (2) AD-19 nie wymienia zbierania Vitest (`vitest/node`, `collect` bez `staticParse`, dziecko Node) jako sposobu testu pokrycia plików fixture'ów; (3) bodźce i stan strony ustawiane w stronie przez `Runtime.evaluate` (licznik kliknięć z `preventDefault`) i asercja na `sessionStorage` po przeładowaniu, jak w 4.16; (4) odpowiedź drivera `playbackInfo().failed` dla `error` i `limit` wymaga modelu odtwarzacza (`netflix.appContext.state.playerApp`), którego zrzuty nie mają: ticket 17.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 31 findings — high 0, medium 0, low 19, false 12, maybe-false 0
- findings:
  - `[low]` `[patch]` (blind-hunter) brak `settle()` przed asercjami braku przeładowania w przypadkach `limit` i nieznanego adresu — przeładowanie decyduje się po komunikacie `screen`; dodano `await current.settle()` przed odczytem znacznika (`e34a5082`).
  - `[false]` `[reject]` (blind-hunter) `ringWhenSet` wraca przy dowolnym elemencie z `box-shadow` — pierścień to z definicji jedyny element z inline `box-shadow` (`ringState`), a `expectRing` żąda `count` 1; obcy element dałby głośną czerwień, nie ukryty błąd; ten sam pomocnik co w 4.10.
  - `[low]` `[reject]` (blind-hunter) `toThrow(file)` to dopasowanie podciągu — żadna nazwa z `screens.json` nie jest podciągiem innej (potwierdziła soczewka luk); poprawka dodałaby wyrażenie regularne bez realnej szkody.
  - `[false]` `[reject]` (blind-hunter) wewnętrzna pętla przypadku usunięcia liczy tę samą relację — pętla sprawdza niezależnie, że każdy dodatkowy brakujący plik ma wszystkie przypadki na usuwanym pliku (z listy przypadków, nie z wyniku testowanej funkcji).
  - `[low]` `[reject]` (blind-hunter) brak asercji, że choć jeden przypadek ma `fixtures` — bez `meta` pierwszy przypadek pada z listą wszystkich plików, więc awaria jest głośna.
  - `[low]` `[reject]` (blind-hunter) pominięte (`skip`/`todo`) przypadki liczą się jako pokrycie — `fixtureCase` tworzy tylko `it`, brak ścieżki do `skip`; bramka liczy `skipped=0` (AD-20).
  - `[false]` `[reject]` (blind-hunter) zagnieżdżony Vitest dziedziczy `VITEST*` z procesu rodzica — dziecko biegnie w workerze Vitest w każdym biegu `test:edge` i zbiera 96 przypadków z kodem 0 (logi `test-1`, `test-3`).
  - `[low]` `[patch]` (blind-hunter) limit dziecka 120 s dłuższy niż 60 s `testTimeout` configu; komentarz „poniżej sekundy” — dodano `{ timeout: CASE_TIMEOUT_MS }` (135 s) obu przypadkom (`e34a5082`); czas kolektora zmierzony 0,8–1,0 s, więc komentarz był trafny.
  - `[false]` `[reject]` (blind-hunter) przypadek błędnej reguły nie testuje prawdziwego harnessu — to decyzja planu (auto), a regres prawdziwego harnessu łapie przypadek `<img src>` na prawdziwym `Fetch.failRequest`.
  - `[low]` `[reject]` (blind-hunter) inne typy zasobów pod originem niż `<img>` — zamiar ticketu to `<img src>`; poprawka to nowy zakres.
  - `[false]` `[reject]` (blind-hunter) wrapper `run.cdp.send` mógłby nie zostać trafiony i nic tego nie sygnalizuje — `ids.length >= 1` i komunikat `(no command)` robią przypadek 4 czerwonym, gdy wrapper nie loguje poleceń.
  - `[low]` `[reject]` (blind-hunter) `waitInPage` wstawia `what` bez ucieczki; `requestAnimationFrame` w ukrytej stronie — wszystkie wywołania podają literały bez apostrofu; `rAF` jak w `ringWhenSet` z 4.10.
  - `[low]` `[patch]` (blind-hunter) `process.exit` zaraz po `stdout.write` może uciąć długą linię JSON na potoku — zapis z wywołaniem zwrotnym przed wyjściem (`e34a5082`).
  - `[false]` `[reject]` (blind-hunter) brak przypięcia wersji Vitest dla `collect`/`meta` — `vitest` 5.0.5 jest w lockfile, a sonda 2 i bieg to potwierdzają.
  - `[low]` `[reject]` (blind-hunter) brak testu ścieżek błędu kolektora — kod 1 i `errors` są obsłużone w przypadku pokrycia (komunikat z wyjściem dziecka); osobny test dałby nową powierzchnię.
  - `[low]` `[reject]` (blind-hunter) `screens.json` i `manifest.json` czytane w kilku miejscach — plan każe pomocniki lokalne w stylu 4.10/4.16, wspólny moduł to ticket 15.
  - `[false]` `[reject]` (blind-hunter) komentarz nagłówka `fixture-cases.ts` nieaktualny — nagłówek przepisany w tym samym diffie (`meta` od deklaracji).
  - `[low]` `[reject]` (blind-hunter) `describeRing` to opakowanie `JSON.stringify`, literał `Fetch.continueRequest` w kilku miejscach — styl, bez szkody; `describeRing` jest w 4.10 identyczny.
  - `[low]` `[reject]` (edge-case-hunter) `toThrow(file)` jako podciąg — ten sam powód co wyżej.
  - `[low]` `[reject]` (edge-case-hunter) `JSON.parse(stdout)` rzuca `SyntaxError` bez wyjścia dziecka — kolektor pisze jedną linię JSON; przy awarii kod ≠ 0 daje wyjście dziecka w komunikacie (asercja kodu jest przed `parse`).
  - `[low]` `[patch]` (edge-case-hunter) limit 120 s dziecka a 60 s `testTimeout` — ten sam korzeń co wyżej, naprawione przez `CASE_TIMEOUT_MS` (`e34a5082`).
  - `[false]` `[reject]` (edge-case-hunter) dziecko dziedziczy `VITEST*` — jak wyżej, bieg dowodzi, że zbiera poprawnie.
  - `[low]` `[reject]` (edge-case-hunter) zabite dziecko po limicie daje kod `error` bez słowa o limicie — przy limicie przypadku 135 s test pada najpierw z limitem testu; rozróżnienie to tylko diagnostyka.
  - `[low]` `[patch]` (edge-case-hunter) `process.exit` po `stdout.write` — ten sam korzeń co wyżej, naprawione (`e34a5082`).
  - `[false]` `[reject]` (edge-case-hunter) kolektor uruchomiony z innego folderu niż `web/` — jedyny wywołujący ustawia `cwd` na `web/`, a nagłówek mówi „Run it in `web/`”.
  - `[low]` `[reject]` (edge-case-hunter) `JSON.parse` złego znacznika w warunku `rAF` zostawia obietnicę bez rozstrzygnięcia — znacznik pisze tylko runtime (`paused-reload.ts`) w formacie JSON; zły znacznik poza zakresem L3 (Design Notes).
  - `[low]` `[patch]` (edge-case-hunter) asercje braku przeładowania tuż po `screen` bez `settle` — ten sam korzeń co pierwszy wiersz, naprawione (`e34a5082`).
  - `[low]` `[patch]` (edge-case-hunter) `nextScreen(seen=1)` mógłby trafić w drugi `screen` starego dokumentu — `screenAfter` bierze pierwszy `screen` po drugim `hello` w liście wiadomości (`e34a5082`).
  - `[false]` `[reject]` (edge-case-hunter) „tylko X” w przypadku usunięcia nie jest ścisłe — to zamierzone: przypadek z dwoma plikami zabiera drugi plik, a pętla pozwala tylko na pliki, których wszystkie przypadki stoją też na X.
  - `[false]` `[reject]` (intent-alignment) `playbackInfo().failed` dla `error` i `limit` poza zakresem — wymaga `netflix.appContext.state.playerApp` (zrzuty go nie mają) i modelu odtwarzacza; Design Notes („Wyprowadzenie z L2”) odsyła to do ticketu 17.
  - `[false]` `[reject]` (intent-alignment) błędna reguła jako wrapper `run.cdp.send`, nie „kopia harnessu” — decyzja planu (auto) z 2026-12-10 (kopia pliku nie działa poza `web/page/edge/`); wymóg verify (2), czerwony przypadek `failRequest`, jest spełniony (przypadek 5).

## Design Notes

**Przypadki i pozycje mapy** (tytuły po angielsku, dev może je skrócić, sens zostaje). Plan zapisuje zamknięcie pozycji; mapę zmienia tylko ticket 14.

| Nr | Zestaw (plik) | Przypadek | Pozycja mapy |
|---|---|---|---|
| 1 | `error.html` | `/watch/1`: `screen` `{error, root:true}`, jedno przeładowanie (drugi `hello`, drugi `screen` `error`, 2 żądania `Document`, znacznik `pending:false`) | `check-netflix-screens#7` (error i przeładowanie na `/watch/1`) |
| 2 | `error.html` | `/watch/1` po przeładowaniu: ring na głównej akcji, strzałki `none`, OK → `screenAction` i 1 klik, Back `handled:false`, na końcu 2 `hello` | `check-netflix-dpad#12` (ring na głównej akcji, `/watch/1`) |
| 3 | `error.html` | nieznany adres: `screen` `error`, bez przeładowania; ring, strzałki, OK, Back | `check-netflix-screens#7` (nieznany adres) i `check-netflix-dpad#12` (nieznany adres) |
| 4 | `error.html` | `<img src>` pod originem: tylko `Fetch.failRequest` | AD-19 „Bez ruchu do serwisu” |
| 5 | `error.html` | błędna reguła w pamięci: sprawdzenie z 4 rzuca z `Fetch.continueRequest` | verify (2) |
| 6 | `limit.html` | `/watch/1`: `screen` `{limit, root:true}`, bez przeładowania | zachowanie wspólne `limit` |
| 7 | `limit.html` | ring na głównej akcji, strzałki `none`, OK → `screenAction` i 1 klik, Back `handled:false` | zachowanie wspólne `limit` |
| 8 | bez Edge | `screens.json`: `error.html` → `error`, `limit.html` → `limit` | — |
| 9 | bez Edge | kolektor: każdy plik `screens.json` ma przypadek | verify (3) |
| 10 | bez Edge | lista w pamięci bez przypadków pliku X → błąd z X, dla każdego pliku | verify (3) |

Razem 7 przypadków z Edge i 3 bez Edge. Na plik (`executed`): `error.html` 5, `limit.html` 2.

**Dziennik poleceń i błędna reguła** (przypadki 4 i 5; szkic, dev może zmienić kształt):

```ts
// After launchEdge, before openFixture. The harness calls the same object, so the field shadows Cdp.prototype.send for its calls too.
const paused = new Map<string, string>();               // requestId -> url (only events without sessionId)
const commands: Array<{ method: string; requestId: string; params: any }> = [];
run.cdp.on('Fetch.requestPaused', (p, sessionId) => { if (sessionId === undefined) paused.set(p.requestId, p.request.url); });
const send = run.cdp.send.bind(run.cdp);
run.cdp.send = (method, params = {}, options = {}) => { /* log Fetch.* with requestId; wrong rule: see below */ return send(method, params, options); };
```

Słuchacz przypadku biegnie po słuchaczu harnessu (kolejność rejestracji), a harness wysyła decyzję w swoim słuchaczu. Błędna reguła decyduje więc po mikrozadaniu (`Promise.resolve().then(...)`): wtedy mapa ma już adres. `Fetch.failRequest` żądania pod originem `https://www.netflix.com` idzie jako `Fetch.continueRequest` z `url` na `https://l3-probe.invalid/<ścieżka>`; reszta bez zmian. Sprawdzenie przypadku 4 (jedna funkcja dla 4 i 5): ≥ 1 wstrzymane żądanie adresu obrazu, a dla każdego jego `requestId` metody poleceń to dokładnie `['Fetch.failRequest']` z `errorReason: 'BlockedByClient'`; komunikat porażki wymienia metody (np. `Fetch.continueRequest`).

- Decision (2026-12-10 (auto), Plan 4.11): verify (2) „harness z błędną regułą, kopia w pamięci” to opakowanie `run.cdp.send` jednego biegu, a nie kopia pliku `harness.ts`. Kopia na dysku nie działa poza folderem `web/page/edge/` (ścieżki z `import.meta.url`), a dziecko Vitest nie dostanie reguły z pamięci bez przełącznika w harnessie albo w pliku testu. Przypadek 5 jest zielony, gdy sprawdzenie przypadku 4 jest czerwone z `Fetch.continueRequest`: to ta sama funkcja, więc czerwień jest czerwienią przypadku `failRequest`. Sonda 1: przy błędnej regule obraz też jest `complete` z `naturalWidth` 0 (adres `.invalid` nie istnieje), więc asercja na obrazie sama nie łapie błędnej reguły; łapie ją dziennik poleceń.
- Decision (2026-12-10 (auto), Plan 4.11): przepuszczone żądanie błędnej reguły idzie na `https://l3-probe.invalid/...`, a nie do serwisu. Sonda 1: Edge 158 przyjmuje `continueRequest` z innym `url` bez błędu (`run.errors` puste).
- Decision (2026-12-10 (auto), Plan 4.11): test pokrycia plików (verify 3) używa zbierania Vitest (`createVitest(...).collect(undefined, { staticParse: false })`) w procesie dziecka, a nie skanu źródeł: `netflix-watch.edge.test.ts` deklaruje pliki przez zmienną (`fixtureCase([file], ...)` w pętli), więc skan tekstu nie zna plików. Pliki przypadku dają `meta` od deklaracji (zmiana `fixture-cases.ts`); bez niej zbieranie nie ma `meta` (sonda 2a i 2b). Przypadek 10 usuwa przypadki pliku w pamięci, jak „kopia w pamięci” z verify (2); AC 2 sprawdza raz prawdziwe usunięcie w kopii roboczej.
- Decision (2026-12-10 (auto), Plan 4.11): brak przeładowania (`limit`, nieznany adres) sprawdza stan, nie czas: `reloadPaused` zapisuje znacznik przed `location.replace`, więc znacznik `null` po `screen` znaczy, że przeładowania nie było. Brak drugiego przeładowania na `/watch/1` (blokada 600 s) sprawdza liczba `hello` i żądań `Document` na końcu przypadku 2, po krokach, które czekają na zdarzenia.
- Decision (2026-12-10 (auto), Plan 4.11): OK na głównej akcji klika przycisk w `<a href="/">`, więc licznik kliknięć woła `preventDefault` (`countClicks(..., cancel: true)` jak w 4.10): bez tego strona przechodzi na `/`, a `Fetch` daje temu dokumentowi `failRequest`.
- Decision (2026-12-10 (auto), Plan 4.11): czas bramki. Sonda 1: przypadek z przeładowaniem ok. 2,5 s, pozostałe ok. 1,5 s, kolektor ok. 0,8 s (sonda 2b). Szacunek: `npm-test-edge` ok. +15 s (7 startów Edge i jedno dziecko kolektora), `selftests` bez zmian (`l3-mutation.test.mjs` bez zmian): razem ok. +15 s, poniżej progu 2 min z Notes epiki. Dev mierzy krok `npm-test-edge` i podaje przyrost wobec 4.16. DW-410 nie jest częścią tego ticketu.
- Decision (2026-12-10 (auto), Plan 4.11): sondy nie znalazły błędu drivera. Gdy dev znajdzie przypadek, w którym driver łamie zachowanie L2: wpis `DW-NEW-4.11-<k>` w `deferred-work.md` z dowodem, bez zmiany drivera, a przypadek sprawdza tylko zachowanie, które zachodzi.

**Wyprowadzenie z L2 (czego L3 nie powtarza, z powodem):**
- Prefiks języka (`/pl-pl/watch/…`), inny tytuł, blokada po 10 min, zły znacznik i `sessionStorage`, który rzuca (`page-error.test.ts`): zegar ściany 600 s i stan przeglądarki, którego zrzut nie daje; L3 sprawdza jedno przeładowanie i blokadę w drugim dokumencie.
- Błąd narysowany w trakcie odtwarzania, trzymanie wideo po przeładowaniu, OK po przeładowaniu, `pause` na ekranie błędu: wymagają `<video>`, które rusza, i modelu odtwarzacza (ticket 17); zrzuty `error.html` i `limit.html` nie mają `<video>`.
- `error` z terminu 10 s bez elementu błędu: sprawdza go `login.html` w `netflix-browsing.edge.test.ts` (zegar strony).
- `limit` z tekstu `body` na `/watch` bez `<video>` i `limit` w widoku błędu bez przycisku: zrzut `limit.html` ma widok błędu z przyciskiem; to zachowanie innych stron, nie tego zrzutu.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.11-dev-edge.vitest.json"` w `web/` -- expected: kod 0, wszystkie przypadki `passed`, 0 `skipped`; zapisać czas i liczbę testów.
- `node tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.11-dev-edge.vitest.json` -- expected: kod 0, liczby z AC 1, brak `L3 FIXTURE-UNKNOWN`.
- AC 2 (raz, po commicie kodu): w kopii roboczej usunąć z `netflix-errors.edge.test.ts` zestaw(y) `limit.html`, uruchomić `npx vitest run --config vitest.edge.config.ts page/edge/fixture-coverage.edge.test.ts` w `web/`, potem `git checkout -- web/page/edge/netflix-errors.edge.test.ts` i ten sam bieg jeszcze raz -- expected: pierwszy bieg kod ≠ 0 z `limit.html` w komunikacie, drugi kod 0; `git status` czysty po cofnięciu.
- `npm run typecheck` i `npm test` w `web/` (albo w bramce) -- expected: kod 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.11` -- expected: `GATE PASS`; najwyżej dwa pełne biegi bramki w etapie dev; jedyny pełny bieg `dotnet test` z `--filter "Category!=Desktop"`; zapisać czas kroku `npm-test-edge` i całej bramki, linie `RUNNER vitest-edge`, `RUNNER node`, `DOTNET`, `MAP`, `EDGE`. Gdy bieg nie skończy się w limicie czasu sesji, AC 3 czeka na bramkę scalenia Epic Leada (jak w 4.16), a plan to mówi.
- Po biegach: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git diff --stat 49bf1289b17c29a2c403187199351a8c80baaf3c` -- expected: tylko pliki z AC 4.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.11-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-screens.ps1` (krok 7: error i przeładowanie na `/watch/1`, nieznany adres) i `tools/check-netflix-dpad.ps1` (krok 12: ring na głównej akcji ekranu błędu) na koncie: `not-applicable`, powód `live checks off`. Edge z oknem, konto Netflix, prawdziwy ekran `limit`, aplikacja: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` to L3 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-10, commit `49bf1289b17c29a2c403187199351a8c80baaf3c`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.11-plan-npmci.log`); `npm run contracts` kod 0 (`4.11-plan-contracts.log`); `npm run build:page` kod 0 (`4.11-plan-build.log`).
- Sonda 1 (plik tymczasowy `web/page/edge/zz-probe-411.edge.test.ts`, usunięty, poza gitem): `npx vitest run --config vitest.edge.config.ts page/edge/zz-probe-411.edge.test.ts` kod 0, 6 przypadków, 26 s (`4.11-plan-probe-1.log`). Wyniki: `error.html` na `/watch/1`: `screen` `error`/`root:true`, drugi dokument (2 × `hello`, 2 × `screen` `error`, 2 żądania `Document` `fulfill`), znacznik `{path:'/watch/1', pending:false}`, ring na `ERROR_ACTION` (40 × 40, w oknie), strzałki `none` z tym samym `id`, OK `screenAction` i 1 klik, Back `handled:false`, ring zostaje. Na `/l3-unknown-path` i `/browse`: `error`, znacznik `null`, 1 `hello`, reszta jak wyżej. `limit.html` na `/watch/1`: `limit`/`root:true`, znacznik `null`, reszta jak wyżej. `<img src>` pod originem: polecenie `Fetch.failRequest`; błędna reguła: `Fetch.continueRequest` na `.invalid`, obraz `complete` z `naturalWidth` 0, `errors` puste. Każdy przypadek bez błędów harnessu.
- Sonda 2 (skrypt tymczasowy `web/zz-probe-411-collect.mjs` i zmiana `fixture-cases.ts` na czas sondy, oba cofnięte, `git status` czysty): (2a) `collect()` domyślne: 21 przypadków, 0 z `meta`, 0,16 s (statyczna analiza, `4.11-plan-probe-2.log`); (2b) `collect(undefined, { staticParse: false })`: 86 przypadków, 65 z `meta.fixtures`, 17 plików z przypadkiem (bez `error.html` i `limit.html`), 0,78 s, kod 0 (`4.11-plan-probe-3.log`).
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.11-plan-edge.vitest.json"`: kod 0, 128 s (maszyna z innymi sesjami), 5 plików, 86 testów `passed`, 0 czerwonych; `4.11-plan-test-1.log`. `l3-fixture-cases.mjs`: kod 0; `error.html` 0, `limit.html` 0, pozostałe: `browse-progress-row` 5, `browse` 10, `login` 4, `modal` 7, `profiles` 5, `search` 4, `title` 4, `watch-audio-subtitle` 5, `watch-bar` 4, `watch-episodes` 4, `watch-next-episode` 2, `watch-series-end` 2, `watch-skip-intro` 3, `watch-speed` 3, `watch-still-watching` 2, `watch-volume` 3, `watch` 2.
- Edge po biegach: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` = 0.
- `dotnet test` i `npm test`: nie uruchomione w etapie plan (bez zmian kodu); biegną w bramce etapu dev.

**Record (dev, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-10/11; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Bieg celowany na drzewie przed commitem: `npx vitest run --config vitest.edge.config.ts page/edge/netflix-errors.edge.test.ts page/edge/fixture-coverage.edge.test.ts`: bieg 1 kod 1 (2 czerwone, `reloads once on a page of a title…` i `after the reload keeps the ring…`: znacznik ma jeszcze pole `at`; naprawione w `pausedMark`), bieg 2 kod 0, 10 `passed`, 9,3 s (`4.11-dev-probe-1.log`, `4.11-dev-probe-2.log`).
- Kolektor: `node page/edge/collect-fixture-cases.mjs` w `web/`: kod 0, 0,86 s, 86 przypadków, 65 z `meta.fixtures`, 17 plików (na bazie, przed nowymi plikami testów).
- Commity: kod `844ef160442e63d7889b65178c0d7a7380742e41`; komunikat pokrycia `c793ee8557981df92c7cd562a37bce9626ababfd`; poprawki po przeglądzie `e34a5082c42ef645867559e1c81a69ee7db43921`.
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.11-dev-edge.vitest.json"` na `844ef160`: kod 0, 92 s (Vitest 90,83 s), 7 plików, 96 `passed`, 0 `skipped`, 0 czerwonych; `4.11-dev-test-1.log`. `node tools/l3-fixture-cases.mjs`: kod 0, `error.html` 5, `limit.html` 2, pozostałe 17 plików bez zmian wobec bazy (`browse-progress-row` 5, `browse` 10, `login` 4, `modal` 7, `profiles` 5, `search` 4, `title` 4, `watch-audio-subtitle` 5, `watch-bar` 4, `watch-episodes` 4, `watch-next-episode` 2, `watch-series-end` 2, `watch-skip-intro` 3, `watch-speed` 3, `watch-still-watching` 2, `watch-volume` 3, `watch` 2), brak `L3 FIXTURE-UNKNOWN`.
- AC 2 na kopii roboczej z usuniętym zestawem `fixtureSuite(['limit.html'], …)` z `netflix-errors.edge.test.ts` (po `c793ee85`): `npx vitest run --config vitest.edge.config.ts page/edge/fixture-coverage.edge.test.ts` kod 1, komunikat `the L3 cases do not stand on: limit.html` (`4.11-dev-ac2-red.log`); po `git checkout -- web/page/edge/netflix-errors.edge.test.ts` kod 0, 2 `passed` (`4.11-dev-ac2-green.log`). Pierwszy bieg, na `844ef160`, dawał czerwień z `limit.html` tylko w różnicy asercji (`expected [ 'limit.html' ] to deeply equal []`): poprawione w `c793ee85`.
- Bramka, bieg 1 z 2 dozwolonych, na `c793ee85`: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.11` kod 0, 1165 s, `GATE PASS` (`4.11-dev-test-2.log`; czerwonych testów brak). Kroki: `dotnet-test` 152,4 s (z `--filter "Category!=Desktop"`, jedyny pełny bieg), `dotnet-list-desktop` 1,5 s, `npm-ci` 2,7 s, `npm-contracts` 3,6 s, `npm-build-shell` 3,0 s, `npm-typecheck` 2,2 s, `npm-test` 17,1 s, `npm-test-edge` 92,4 s, `selftests` 481,6 s, `coverage-map` 6,1 s. Linie: `DOTNET passed=6367 failed=0 skipped=0 desktopExcluded=110`; `RUNNER dotnet passed=3775 failed=0 skipped=0`; `RUNNER vitest passed=2476 failed=0 skipped=0`; `RUNNER vitest-edge passed=96 failed=0 skipped=0`; `RUNNER node passed=115 failed=0 skipped=0`; `RUNNER selftest passed=5120 failed=0 skipped=0`; `RUNNER check passed=1410 failed=0 skipped=16`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `EDGE version=158.0.4370.61`; `MAP covered=2 live-only=252 gap=31`; `DOTNET-SDK version=10.0.402`. `vitest-edge` 96 = 86 + 10 nowych przypadków (7 z Edge i 3 bez Edge).
- Czas bramki dodany przez ten ticket: `npm-test-edge` 92,4 s dla 96 testów wobec 83 s dla 86 testów w 4.16, czyli ok. +9 s (zgodnie z szacunkiem ok. +15 s w Design Notes: 7 startów Edge po ok. 1 s i dziecko kolektora ok. 1 s); pozostałe kroki bez zmian kodu; cała bramka 1165 s. Wpisu DW-410 nie dodano (brief).
- Po poprawkach z przeglądu (`e34a5082`, tylko trzy pliki `web/page/edge/`): `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.11-dev-edge-2.vitest.json"` kod 0, 98 s, 7 plików, 96 `passed`, 0 `skipped`, 0 czerwonych; `4.11-dev-test-3.log`; `l3-fixture-cases.mjs`: `error.html` 5, `limit.html` 2. Drugi pełny bieg bramki nie był potrzebny w dev: poprawki dotykają tylko plików testów Edge, które ten bieg wykonał w całości; bramkę scalenia biegnie Epic Lead.
- Edge po biegach: liczba procesów `msedge.exe` z `ms-l3-edge-*` = 0.
- `git diff --stat 49bf1289b17c29a2c403187199351a8c80baaf3c HEAD`: tylko `fixture-cases.ts`, `collect-fixture-cases.mjs`, `fixture-coverage.edge.test.ts`, `netflix-errors.edge.test.ts` i ten plan (AC 4).
- Live: `check-netflix-screens`, `check-netflix-dpad` na koncie, Edge z oknem, prawdziwy ekran `limit`, aplikacja: `not-applicable`, powód `live checks off` (etap weryfikacji też wyłączony: `verification stage off`).

## Auto Run Result

Status: built. Etap dev (bmad-build-auto, `4.11 full`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `49bf1289b17c29a2c403187199351a8c80baaf3c`, HEAD kodu `e34a5082c42ef645867559e1c81a69ee7db43921`, 2026-12-11.

- Zmiana: przypadki L3 `error.html` (5) i `limit.html` (2) w `netflix-errors.edge.test.ts`, w tym `<img src>` pod originem (tylko `Fetch.failRequest`) i błędna reguła w pamięci (czerwień z `Fetch.continueRequest`); kolektor Vitest `collect-fixture-cases.mjs` i test pokrycia `fixture-coverage.edge.test.ts` (każdy z 19 plików `screens.json` ma przypadek, usunięcie przypadków jednego pliku daje błąd z jego nazwą); `fixtureCase` ustawia `meta.fixtures` przy deklaracji.
- Pliki: `web/page/edge/fixture-cases.ts` (`meta` w opcjach `it`), `web/page/edge/collect-fixture-cases.mjs`, `web/page/edge/fixture-coverage.edge.test.ts`, `web/page/edge/netflix-errors.edge.test.ts`, ten plan.
- Przegląd (thorough, 4 soczewki): 31 pozycji, high 0, medium 0, low 19, false 12. Poprawki (`patch`): 4 wpisy `low` (7 wierszy) w `e34a5082`: `settle()` przed asercjami braku przeładowania, `screenAfter`, limit 135 s przypadków pokrycia, zapis kolektora z wywołaniem zwrotnym. Odroczone: 0. Odrzucone: 24 wiersze, każdy z powodem w `## Review Triage Log`.
- `followup_review_recommended: false` (poprawiono tylko wpisy `low`; zero poprawek `high` i `medium`). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak (bez `DW-NEW-4.11-<k>`).
- Weryfikacja: `npm run test:edge` kod 0, 96 `passed`, 0 `skipped` (przed i po poprawkach); `l3-fixture-cases.mjs`: wszystkie 19 plików ≥ 1, `error.html` 5, `limit.html` 2, 17 pozostałych bez zmian; AC 2 czerwone z `limit.html` i zielone po cofnięciu; `GATE PASS` na `c793ee85` (bieg 1 z 2), `vitest-edge passed=96 failed=0 skipped=0`; czas `npm-test-edge` 92,4 s (+9 s wobec 4.16), bramka 1165 s. Live: `not-applicable`, `live checks off`.
- Zamknięcie pozycji mapy: `check-netflix-screens#7` przypadki 1 i 3, `check-netflix-dpad#12` przypadki 2 i 3 (mapę zmienia ticket 14).
- Ryzyko resztkowe: kolektor opiera się na programowym API `collect` Vitest 5 (znane z planu; ostrzeżenie: zmiana wersji Vitest może zmienić kształt wyniku, a test pokrycia padnie głośno); drugi pełny bieg bramki po `e34a5082` nie odbył się, zrobi go bramka scalenia.
- Braki tekstu AD do `Open`, bez zmiany AD: patrz `## Implementation Notes` (4 pozycje).

Poprzedni zapis, etap plan:

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `49bf1289b17c29a2c403187199351a8c80baaf3c`, 2026-12-10.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (`fixture-cases.ts`, kolektor, test pokrycia, przypadki ekranów, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, Vitest i bramki, bez TBD.
- Dwie sondy na bazie (pliki tymczasowe, usunięte; `git status` czysty): sonda 1 w headless Edge na fixture'ach potwierdziła `error` z jednym przeładowaniem na `/watch/1`, `error` bez przeładowania pod nieznanym adresem, `limit` bez przeładowania, ring na głównej akcji, strzałki `none`, OK `screenAction` z 1 klikiem, Back `handled:false`, `failRequest` dla `<img src>` pod originem i błędną regułę `continueRequest` na `.invalid` bez ruchu do serwisu. Sonda 2 potwierdziła, że zbieranie Vitest bez `staticParse` z `meta` od deklaracji zna pliki każdego przypadku (17 z 19 plików na bazie). Błędu drivera nie znaleziono.
- Test bazowy: `npm run test:edge` kod 0 (86 passed, 128 s). Kod produktu bez zmian.
- Czas bramki: szacunek ok. +15 s (`npm-test-edge`: 7 startów Edge i jedno dziecko kolektora; `selftests` bez zmian); pomiar robi dev.
- Zamknięcie pozycji mapy (zapis w planie, mapę zmienia ticket 14): `check-netflix-screens#7` przypadki 1 i 3, `check-netflix-dpad#12` przypadki 2 i 3 (Design Notes).
- Braki tekstu AD (do `Open`, bez zmiany AD): (1) AD-19 nie mówi, że przypadek L3 może opakować klienta CDP harnessu w pamięci (`run.cdp.send`), żeby pokazać czerwień przy błędnej regule `Fetch`; (2) AD-19 nie wymienia zbierania Vitest (`vitest/node`, `collect` bez `staticParse`) jako sposobu na test pokrycia plików fixture'ów; (3) i (4) z 4.16 bez zmian (bodźce i stan strony ustawione w stronie przez `Runtime.evaluate`; stan `sessionStorage` z przeładowania jako asercja).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.
