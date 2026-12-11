---
title: 'L3 Netflix: fakty odtwarzania z modelu odtwarzacza (pagePlayback, film i odcinek)'
type: feature
ticket: '17'
created: '2026-12-11'
status: built
baseline_revision: 'f37c99967b988ec9ba9fc2b28f2c335b1a8a717b'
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

**Problem:** Pozycje mapy `check-netflix-playback#2` (pierwszy `pagePlayback` odcinka, pola AD-7 zgodne z modelem sesji `watch…`, DW-170) i `#5` (film: `kind: film` i cztery pola `null`) mają status `gap` z właścicielem tej epiki. Te fakty sprawdza dziś tylko `playback.test.ts` w jsdom. Żaden przypadek L3 nie daje stronie modelu odtwarzacza, więc w prawdziwym Edge driver nigdy nie zwraca `playbackInfo` i runtime nie wysyła faktu `playback`.

**Approach:** Nowy plik `web/page/edge/netflix-playback.edge.test.ts`. Przypadek buduje esbuildem skrypt IIFE z `player-model.fixture.ts` i rejestruje go przez `Page.addScriptToEvaluateOnNewDocument` przed `openFixture` (przed bundlem). Skrypt ustawia `window.netflix` przez `playingModel(...)` tego modułu. Na `watch.html` przypadek ustawia w stronie stan `<video>` (bez strumienia), czeka na pierwszą kopertę `playback` z bindingu i porównuje każde pole z modelem. Trzy przypadki z Edge (odcinek, film, kopia modelu z innym id odcinka) i dwa bez Edge (skan kopii wartości `EPISODE_ID`).

## Boundaries & Constraints

**Always:**
- Model w stronie pochodzi tylko z `web/page/drivers/netflix/player-model.fixture.ts`: kod (`netflixModel`, `playingModel`) ze skryptu esbuild tego pliku, dane (`show`, `movie`, `FILM_ID`, `EPISODE_ID`, `SERIES_ID`) z importu tego samego modułu w teście. Kopia modelu w przypadku ujemnym powstaje w pamięci (`{ ...show, currentEpisode: <id> }`), a nowe id bierze z `show.seasons`, nie z literału.
- Skrypt modelu nie zostawia w stronie globalnej nazwy poza `window.netflix`: IIFE esbuild (`globalName`) jest w środku funkcji strzałkowej (sonda 1: `typeof window.__msL3PlayerModel` = `undefined`).
- Każdy przypadek z Edge powstaje przez `fixtureSuite`/`fixtureCase(['watch.html'], …)`, ma jeden start Edge (`launchEdge` w przypadku, `close` w `afterEach`, jak w `netflix-watch.edge.test.ts`) i kończy się `expect(run.errors).toEqual([])`.
- Czekanie na zdarzenie albo stan z limitem, nigdy stały czas jako warunek (DW-463): `waitMessage` (`hello`, `screen`, `playback`), `settle`. Brak faktu przed bodźcem to stan (`messagesOf(run, 'playback')` puste po `screen` i `settle`), nie odczekany czas.
- Bodziec w stronie przez `run.cdp.evaluate`, jak w 4.9, 4.10, 4.11 i 4.16: własności `paused: false`, `ended: false`, `readyState: 4`, `currentTime: 42.5`, `duration: 3000` na elemencie `<video>` (`Object.defineProperty`, `configurable: true`) i zdarzenie `playing` na nim. Driver i runtime działają bez zmian.
- Porównanie pól jedną funkcją, której komunikat porażki wymienia nazwę każdego złego pola (`videoId`, `episode`, …), także pola brakującego i nadmiarowego.
- Pliki `.ts` jak w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku. Pomocniki lokalne w stylu 4.10/4.11/4.16, bez wspólnego modułu (ticket 15).

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts`, `web/page/edge/harness.ts`, `page-steps.ts`, `fixture-cases.ts`, `collect-fixture-cases.mjs`, istniejących plików `*.edge.test.ts`, `web/vitest.edge.config.ts`, `web/package.json`, `web/scripts/build-page.mjs`, plików C# w `tests/`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `tools/l3-mutation.test.mjs`, `tools/l3-fixture-cases.mjs`, `ci.yml`.
- Zmiana drivera (`web/page/drivers/netflix/*.ts`), modelu testowego `player-model.fixture.ts`, `playback.test.ts`, runtime, plików HTML fixture'ów, `layout.css`, `screens.json`.
- Druga kopia wartości modelu (literał `82000102`, obiekt `show` albo `movie` przepisany w teście), skrypt modelu zapisany jako plik w repo albo w `dist/`.
- Strumień wideo w stronie (`srcObject`, `captureStream`, plik mediów przez `Fetch`): AD-19 mówi, że fixture'y `watch` biegną bez strumienia wideo. DRM.
- Zmiana `tools/coverage-map.json` (tylko ticket 14), architektury, starych wpisów DW. Wpis DW-410.
- Ruch do serwisu, Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Odcinek z adresu serialu (DW-135, DW-170) | model `playingModel(EPISODE_ID, show)`; `watch.html` pod `/watch/<SERIES_ID>`; bodziec po `screen` | pierwszy `screen` ma nazwę z `screens.json` (`watch`); przed bodźcem 0 faktów `playback`; potem dokładnie 1 koperta `{ v: 1, type: 'playback', id: null }` z `payload` = `{ state: 'playing', position: 42.5, duration: 3000, title: show.title, kind: 'episode', videoId: EPISODE_ID, seriesId: String(show.id), season, episode, lastInSeason }`; `season`, `episode` i `lastInSeason` z `show.seasons` dla `EPISODE_ID` | — |
| Film | model `playingModel(FILM_ID, movie)`; `watch.html` pod `/watch/<FILM_ID>`; bodziec | 1 koperta `playback`; `payload` = `{ state: 'playing', position: 42.5, duration: 3000, title: movie.title, kind: 'film', videoId: FILM_ID, seriesId: null, season: null, episode: null, lastInSeason: null }` | — |
| Kopia modelu z innym id odcinka (verify 2) | model `playingModel(<inne id>, { ...show, currentEpisode: <inne id> })`, `<inne id>` = pierwszy odcinek `show.seasons` różny od `EPISODE_ID`; adres i bodziec jak w odcinku | porównanie z oczekiwaniem odcinka rzuca błąd z nazwą pola `videoId` (i `episode`); `run.errors` puste | — |
| Brak drugiej kopii (verify 3) | skan plików tekstowych `web/` i `tools/` (bez `node_modules` i `dist`) na `EPISODE_ID` | wartość jest tylko w `player-model.fixture.ts` i w testach L2 (`web/page/**/*.test.ts` bez `*.edge.test.ts`) | plik spoza listy: błąd z jego ścieżką |
| Kopia w pamięci (verify 3, strona ujemna) | ta sama funkcja skanu na liście plików z repo plus plik w pamięci `page/edge/copy.edge.test.ts` z wartością | wynik zawiera tylko ten plik | — |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/player-model.fixture.ts` (bez zmian) -- jedyne źródło modelu: `FILM_ID`, `SERIES_ID`, `EPISODE_ID`, `movie`, `show`, `netflixModel`, `playingModel(key, video, movieId = key)` `:57-59`. Moduł ma tylko kod przeglądarki (bez importów), więc esbuild robi z niego IIFE (sonda 1: 3103 bajty, 4–27 ms).
- `web/page/drivers/netflix/driver.ts` (tylko do odczytu) -- `playbackInfo` `:878-899` (brama `/watch/<id>`, sesja `watch…` przez `playingTitleId` `:527-540`, wpis `videoMetadata[id]._metadataObject.video`, `failed` z ekranu `error`/`limit`); `episodePlace` `:510-521` (`season`/`episode` z `seq`, `lastInSeason` = żaden odcinek sezonu nie ma większego `seq`).
- `web/page/runtime/playback.ts` (tylko do odczytu) -- `watchPlayback`: nasłuch `play`, `playing`, `pause`, `ended`, `error` w fazie capture na `document` `:90`, timer 1 s; brak faktu, gdy `<video>` jest `paused` z `readyState < 2` przy pierwszym fakcie `:69`; `position`/`duration` przez `secondsOrZero` z elementu `:63`; fakt = metadane bez `failed` + `state` + `seen` `:74-77`.
- `web/page/drivers/netflix/playback.test.ts` (L2; tylko do odczytu) -- te same fakty w jsdom; L3 nie powtarza przypadków z listy w Design Notes.
- `web/page/edge/harness.ts` (bez zmian) -- `launchEdge` `:231`; `openFixture` rejestruje bundle przez `Page.addScriptToEvaluateOnNewDocument` `:550-551` i usuwa tylko swój poprzedni skrypt, więc skrypt modelu dodany przed nim zostaje i biegnie pierwszy; `waitMessage` `:610-636`; `settle`; `run.cdp.evaluate`.
- `tools/cdp.mjs` (bez zmian) -- tryb `fixture` po swoim `Fetch.enable` przepuszcza `Page.addScriptToEvaluateOnNewDocument` (odrzuca tylko `Runtime.enable`, `Fetch.disable` i `Input.*` spoza zaufanych klawiszy) `:250-277`.
- `web/page/edge/netflix-watch.edge.test.ts` (tylko do odczytu) -- wzór pliku: komentarz nagłówka `:1-15`, `newRoot`/`afterEach` `:89-103`, `listedScreen` `:106-111`, `startUrl` `:113-115`, `screenOf` `:126-128`.
- `web/page/edge/fixture-cases.ts`, `page-steps.ts` (bez zmian) -- `fixtureSuite`, `fixtureCase` (pliki w `meta` od deklaracji; kolektor 4.11 i `l3-fixture-cases.mjs` je liczą); `messagesOf`.
- `web/package.json` -- `esbuild` 0.28.2 jest w `devDependencies` (używa go `scripts/build-page.mjs`); nowa zależność nie jest potrzebna. Strażnik AD-19 (`BrowserAutomationGuardTests.cs`) zakazuje tylko frameworków automatyzacji.
- `web/tsconfig.json` -- `page/edge` jest wyłączony z `tsc`; nowy plik nie wchodzi do `typecheck`.
- `tools/coverage-map.json:1079-1103` (bez zmian; ticket 14) -- `check-netflix-playback#2` i `#5`, `gap`, właściciel ta epika.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/netflix-playback.edge.test.ts` -- nowy plik: komentarz nagłówka (co sprawdza, skąd model, bodziec bez strumienia, czego L2 nie powtarza); `modelScript(key, video, movieId?)` (esbuild `build` z `bundle: true`, `format: 'iife'`, `globalName`, `platform: 'browser'`, `target: 'es2022'`, `write: false`; wynik w funkcji strzałkowej z `window.netflix = <global>.playingModel(<JSON>)`; build raz na plik, wynik w pamięci); `start(path, key, video)` (`launchEdge`, skrypt modelu, `openFixture` `watch.html`, `hello`); `stimulate` (bodziec z Boundaries); `expectedEpisode(video, id)` i `expectedFilm(video, id)` (oczekiwane pola z modelu); `factMismatches`/`expectFactOfModel` (komunikat z nazwami pól); 3 przypadki z Edge i 2 bez Edge z tabeli Design Notes; przypadek bez Edge „screens.json gives watch.html the screen that its cases expect” nie jest potrzebny (przypadki z Edge porównują `screen` z `screens.json`). -- verify (1), (2), (3).
- [x] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge`, przyrost bramki), liczby przypadków na plik, logi i czerwone testy w `## Verification`; zamknięcie pozycji mapy i przegląd verify (1)–(4) w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy z 5 przypadków `netflix-playback.edge.test.ts` ma `passed`, 0 `skipped`, a `node ../tools/l3-fixture-cases.mjs <plik>` daje `watch.html` 5 (baza 2), te same liczby co na bazie dla 18 pozostałych plików i brak `L3 FIXTURE-UNKNOWN`.
- Given kopia robocza z literałem wartości `EPISODE_ID` dopisanym na czas biegu w komentarzu `netflix-playback.edge.test.ts` (zmiana cofnięta po biegu), when biegnie `npx vitest run --config vitest.edge.config.ts page/edge/netflix-playback.edge.test.ts -t "no second copy"` w `web/`, then kod ≠ 0, a komunikat przypadku zawiera `page/edge/netflix-playback.edge.test.ts`; po cofnięciu ten sam bieg ma kod 0.
- Given kopia robocza, w której `start` przypadku odcinka podaje `playingModel(FILM_ID, movie)` zamiast modelu odcinka (zmiana cofnięta po biegu), when biegnie `npx vitest run --config vitest.edge.config.ts page/edge/netflix-playback.edge.test.ts` w `web/`, then przypadek odcinka jest czerwony, a komunikat wymienia co najmniej `kind` i `videoId`; po cofnięciu kod 0.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.17` (dev albo bramka scalenia Epic Leada), then ostatnia linia `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`) i linia `RUNNER vitest-edge passed=101 failed=0 skipped=0` (96 + 5 nowych przypadków).
- Given ta gałąź, when czytamy `git diff --stat f37c99967b988ec9ba9fc2b28f2c335b1a8a717b`, then zmienione są tylko `web/page/edge/netflix-playback.edge.test.ts` i ten plan (plus `deferred-work.md`, gdy dev albo review doda wpis `DW-NEW-4.17-<k>`).

## Implementation Notes

- 2026-12-11, Dev 4.17 (bmad-build-auto, route full), ALDER (B760 Pro RS/D4, Windows 11 Home). Kod: jeden nowy plik `web/page/edge/netflix-playback.edge.test.ts` (commit 8519da9abf0079f37931469e2cd873277355288f). Driver, runtime, harness, `tools/cdp.mjs`, `run-gates.ps1`, mapa i testy C# bez zmian.
- Kształt jak w szkicu planu: `modelScript(key, video)` (esbuild raz na plik, IIFE w funkcji strzałkowej, `window.netflix = playerModel.playingModel(JSON, JSON)`); `start` rejestruje skrypt przez `Page.addScriptToEvaluateOnNewDocument` przed `openFixture`; `firstFact` sprawdza `screen` z `screens.json`, 0 faktów przed bodźcem (po `settle`), daje bodziec (własności `<video>` + zdarzenie `playing`), czeka na `playback` z bindingu i sprawdza dokładnie 1 kopertę; `expectedEpisode`/`expectedFilm` liczą pola z modelu; `factMismatches`/`expectFactOfModel` rzucają błąd, którego wiersze zaczynają się nazwą pola (też brakującego i nadmiarowego). Różnica wobec szkicu: `modelScript` nie ma trzeciego parametru `movieId` (`playingModel` domyślnie bierze `key`, a żaden przypadek nie potrzebuje innego).
- Przypadek 3 (verify 2): kopia w pamięci `{ ...show, currentEpisode: other.id }`, `other` = pierwszy odcinek `show.seasons` różny od `EPISODE_ID`; ta sama funkcja `expectFactOfModel` rzuca z `videoId:` i `episode:` w komunikacie.
- Skan (przypadki 4 i 5): `web/` i `tools/` bez `node_modules` i `dist`; ścieżki od korzenia repo (`web/page/edge/netflix-playback.edge.test.ts`); plik testu nie zawiera wartości `EPISODE_ID` (używa importu).
- Zamknięcie pozycji mapy (zapis; mapę zmienia ticket 14): `check-netflix-playback#2` = przypadek 1 (`vitest-edge:page/edge/netflix-playback.edge.test.ts#watch.html: the first pagePlayback from the injected player model > an episode at the address of the series: the AD-7 fields of the entry of the watch session`); `#5` = przypadek 2 (`... > a film: kind film and four null fields`).
- Przegląd verify: (1) przypadki odcinka i filmu zielone, porównanie z modelem; (2) przypadek 3 zielony, a mutacja AC 3 daje czerwień z `kind:` i `videoId:`; (3) przypadek 4 zielony, mutacja AC 2 czerwona z ścieżką pliku; (4) `npm test`, `npm run typecheck`, `dotnet test --filter "Category!=Desktop"` i bramka: `GATE PASS` w drugim biegu (patrz Verification).
- Decision (2026-12-11 (auto), Dev 4.17): AD-19 nie ma tekstu o modelu odtwarzacza wstrzykniętym przez przypadek L3 ani o stanie `<video>` ustawionym w stronie bez strumienia: moja decyzja to ta z Design Notes (skrypt esbuild przez `Page.addScriptToEvaluateOnNewDocument`, bodziec przez `Runtime.evaluate` w stronie); brakujący tekst AD idzie do `Open` handoffu, bez zmiany AD.
- Czas bramki: krok `npm-test-edge` 99,4 s w biegu 1 i 95,8 s w biegu 2 (101 przypadków) wobec 92,4 s w 4.11 (96 przypadków): przyrost ok. +3 do +7 s; cała bramka 1165 s (bieg 1, FAIL) i 1147 s (bieg 2, PASS) wobec ok. 1165 s bazy z briefu; poniżej progu 2 min z Notes epiki.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 18 findings (11 of blind-hunter, 7 of edge-case-hunter; verification-gap 0; intent-alignment gave readings only) in 15 rows, the members of a shared root cause in one row — high 0, medium 0, low 18, false 0, maybe-false 0; routes: patch 2 rows, reject 13 rows
- findings:
  - `[low]` `patch` (blind 1) case 3 checks its own helper and not that the page took the id from the session — the page has the same address in both cases; fixed: `expect(fact.payload.videoId).toBe(String(other.id))` added (commit ed9375a).
  - `[low]` `patch` (blind 2, edge 4) the checks of case 3 are loose (`toContain` anywhere; an envelope failure would pass as a missing field) — fixed: the set of bad fields must equal `['videoId', 'episode']`, the message must start with the header of the field mismatch and have lines that start with `videoId: ` and `episode: ` (commit ed9375a).
  - `[low]` `reject` (blind 3) the oracle repeats the driver and covers one point (season 1, episode 2) — the ticket asks for the episode of the model of the L2 test and the film; more seasons and `lastInSeason: true` are model variants that L2 checks (Design Notes, "Wyprowadzenie z L2"); extra cases change the count of 101 in AC 4.
  - `[low]` `reject` (blind 4, edge 1, edge 2) the scan looks only for `EPISODE_ID`, only in `web/` and `tools/`, in some file types, and may meet generated folders or an 8-digit run in a hash — verify (3) of the ticket names the value `82000102` and these two folders; the run over the real tree and both gates are green; a digit run of the exact value in a lock file hash is not plausible, and a guard adds branches.
  - `[low]` `reject` (blind 5) case 5 does not show that the allowed files are not reported, and the tree is read twice — case 4 shows that: the value is in `player-model.fixture.ts` and `playback.test.ts` and the result is empty; the second read takes about 20 ms.
  - `[low]` `reject` (blind 6) no guard for a missing `<video>` — `cdp.evaluate` fails loudly with the exception of the page; a fixture of `watch.html` without a video is a red case, as it should be.
  - `[low]` `reject` (blind 7) "exactly one envelope" depends on the time of `settle` — the same absence check that 4.11 and 4.16 use (state after `settle`, not a wait); the first fact comes from an event and a stable element, and the runtime has no other source of a fact before its 30 s heartbeat.
  - `[low]` `reject` (blind 8) the plan is inconsistent (the Auto Run Result of the plan stage, empty logs, a task that says a case is not needed) — a fix edits this build's plan; the Auto Run Result is rewritten in Finalize anyway.
  - `[low]` `reject` (blind 9) the flaky C# test has no DW entry — the shape (a wall-clock limit next to a fake clock under gate load) is DW-434 (open, names `MoonlightAppModeLoopTests.cs`) and DW-463; the test passed alone and in the second gate; the old entries are not edited here; goes to `Open`.
  - `[low]` `reject` (blind 10) the gap of the AD-19 text has no durable place — the brief says it goes under `Open` of the handoff, no AD change.
  - `[low]` `reject` (blind 11) absolute paths of the machine in the record — the same record style as the earlier plans; the logs are outside the repo by the rule of the brief.
  - `[low]` `reject` (edge 3) no guard for a payload that is not an object — the payload comes from the runtime of the repo and a bad one makes the test red with a `TypeError`; no named harm.
  - `[low]` `reject` (edge 5) the other episode has the same `seq` as the case's episode if the model changes — the model is the one of the L2 tests and today the two differ (1 and 2); a red case is the right answer to a changed model.
  - `[low]` `reject` (edge 6, claim) the task text names `movieId` and `stimulate`, the code has no such parameter and function — a fix edits this build's plan; the difference is recorded in Implementation Notes.
  - `[low]` `reject` (edge 7, claim) "jedyny pełny bieg dotnet test" — the plan's line says the one full `dotnet test` of a gate run; two gate runs are recorded as they ran (the limit of the brief); a fix edits this build's plan.

## Design Notes

**Przypadki i pozycje mapy** (tytuły po angielsku; dev może je skrócić, sens zostaje; ticket 14 cytuje je jako `vitest-edge:page/edge/netflix-playback.edge.test.ts#<suite> > <case>`). Plan zapisuje zamknięcie pozycji; mapę zmienia tylko ticket 14.

| Nr | Zestaw | Przypadek | Pozycja mapy |
|---|---|---|---|
| 1 | `fixtureSuite(['watch.html'], 'watch.html: the first pagePlayback from the injected player model')` | `an episode at the address of the series: the AD-7 fields of the entry of the watch session` | `check-netflix-playback#2` |
| 2 | to samo | `a film: kind film and four null fields` | `check-netflix-playback#5` |
| 3 | to samo | `a copy of the model with another episode id gives a failure that names the field` | verify (2) |
| 4 | `describe('the player model of L3')` (bez Edge) | `comes from player-model.fixture.ts: no second copy of the episode id` | verify (3) |
| 5 | to samo | `a second copy of the episode id in another file is found` | verify (3), strona ujemna |

Razem 3 przypadki z Edge i 2 bez Edge. Na plik (`executed`): `watch.html` 2 → 5.

**Szkic skryptu modelu** (dev może zmienić kształt, nie źródło):

```ts
const MODEL_FILE = fileURLToPath(new URL('../drivers/netflix/player-model.fixture.ts', import.meta.url));
let modelCode: Promise<string> | null = null;   // one esbuild run per file
async function modelScript(key: string, video: unknown, movieId: unknown = key): Promise<string> {
  modelCode ??= build({ entryPoints: [MODEL_FILE], bundle: true, format: 'iife', globalName: 'playerModel', platform: 'browser', target: 'es2022', write: false, logLevel: 'silent' }).then((out) => out.outputFiles[0]!.text);
  return `(() => {\n${await modelCode}\nwindow.netflix = playerModel.playingModel(${JSON.stringify(key)}, ${JSON.stringify(video)}, ${JSON.stringify(movieId)});\n})();`;
}
// after launchEdge, before openFixture:
await run.cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: await modelScript(EPISODE_ID, show) });
```

- Decision (2026-12-11 (auto), Plan 4.17): model odtwarzacza w L3 to skrypt IIFE zbudowany esbuildem z `player-model.fixture.ts` w czasie biegu testu, zarejestrowany przez `Page.addScriptToEvaluateOnNewDocument` testu przed `openFixture`. Harness się nie zmienia. Dane wywołania (`show`, `movie`, id) idą jako JSON z importu tego samego modułu. Odrzucone: `Function.prototype.toString` funkcji z importu (Vitest transformuje kod, wynik zależy od transformacji); plik skryptu w repo (druga kopia, którą trzeba budować); opcja w `openFixture` (zmiana harnessu, poza tym ticketem). AD-19 nie ma tekstu o modelu odtwarzacza wstrzykniętym przez przypadek: do `Open`.
- Decision (2026-12-11 (auto), Plan 4.17): pola `state`, `position` i `duration`. Bez strumienia `<video>` w headless Edge ma `paused: true`, `readyState: 0`, `currentTime: 0`, `duration: NaN` (sonda 1), więc runtime nie wysyła pierwszego faktu (`playback.ts:69`; sonda 1: 0 faktów po 3 s bez bodźca). L3 ustawia w stronie własności elementu i zdarzenie `playing` (Boundaries) i sprawdza: `state: 'playing'`, `position: 42.5`, `duration: 3000`, czyli wartości, które runtime czyta z elementu `<video>`. L3 nie sprawdza prawdziwego strumienia, `readyState` z mediów, DRM ani zmian stanu (`paused`, `ended`, `error`, heartbeat 30 s): to L2 i żywy check. Wartości 42.5 i 3000 różnią się od 120.5 i 1500 z L2, więc przypadek nie przechodzi przez przypadek zbieżny z L2.
- Decision (2026-12-11 (auto), Plan 4.17): odcinek pod adresem serialu (`/watch/<SERIES_ID>`), z wpisem i sesją odcinka. To kształt z pomiaru DW-135 i powód DW-170: `videoId` pochodzi z sesji `watch…`, nie z adresu. Film pod `/watch/<FILM_ID>`.
- Decision (2026-12-11 (auto), Plan 4.17): oczekiwane pola liczy test z modelu: `title` = `video.title`, `videoId` = id sesji (`EPISODE_ID`, `FILM_ID`), `seriesId` = `String(show.id)`; `season` = `seq` sezonu z odcinkiem `EPISODE_ID`, `episode` = `seq` tego odcinka, `lastInSeason` = żaden odcinek tego sezonu nie ma większego `seq`. To odczyt modelu, nie kopia wartości.
- Decision (2026-12-11 (auto), Plan 4.17): verify (2) to przypadek 3: kopia modelu w pamięci z `currentEpisode` i kluczem równym pierwszemu odcinkowi `show.seasons` różnemu od `EPISODE_ID` (sonda 1: fakt z `videoId` innego odcinka i `episode: 1`). Przypadek jest zielony, gdy `expectFactOfModel(fakt, oczekiwanie odcinka)` rzuca z `videoId` i `episode` w komunikacie: to ta sama funkcja co w przypadku 1, więc jej czerwień jest czerwienią przypadku odcinka (wzór 4.11, przypadek 5).
- Decision (2026-12-11 (auto), Plan 4.17): verify (3) to skan tekstu plików `.ts`, `.tsx`, `.mjs`, `.js`, `.json`, `.html` w `web/` i `tools/` (bez folderów `node_modules` i `dist`) na `EPISODE_ID`. Dozwolone: `web/page/drivers/netflix/player-model.fixture.ts` i testy L2 (`web/page/**/*.test.ts` poza `*.edge.test.ts`). Dziś wartość jest tylko w `player-model.fixture.ts` i `playback.test.ts` (grep na bazie; pliki `_bmad-output/` to tekst ticketu, nie kod, i są poza skanem). Przypadek 5 dodaje w pamięci plik z wartością i sprawdza, że skan go zgłasza.
- Decision (2026-12-11 (auto), Plan 4.17): czas bramki. Sonda 1: przypadek z Edge 1,0–1,7 s, esbuild 4–27 ms, skan poniżej 1 s (szacunek). Szacunek: `npm-test-edge` ok. +5 s (3 starty Edge), `selftests` bez zmian: razem ok. +5 s, poniżej progu 2 min z Notes epiki. Dev mierzy krok `npm-test-edge` i podaje przyrost wobec 4.11 (92,4 s). DW-410 nie jest częścią tego ticketu.
- Decision (2026-12-11 (auto), Plan 4.17): sonda nie znalazła błędu drivera ani runtime. Gdy dev znajdzie zachowanie, które łamie L2: wpis `DW-NEW-4.17-<k>` w `deferred-work.md` z dowodem, bez zmiany drivera, a przypadek sprawdza tylko to, co zachodzi.
- Decision (2026-12-11 (auto), Plan 4.17): `failed` w `playbackInfo` dla `error` i `limit` (otwarte w 4.11, punkt 4 do `Open`) zostaje poza tym ticketem. Ticket zamyka tylko `#2` i `#5`; zrzuty `error.html` i `limit.html` nie mają `<video>`, a przejście `watch` → `error` w jednym dokumencie sprawdza L2 (`playback.test.ts:563-595`).

**Wyprowadzenie z L2 (czego L3 nie powtarza, z powodem):**
- Prefiks języka i zapytanie w adresie, `getMovieId()` jako liczba albo tekst, sesja bez tytułu obok sesji z tytułem, sesja `preview-`, dwie sesje `watch…`, brak `currentEpisode`, złe `seasons` i `seq`, tytuł pusty, brak `type`, wyjątki `getState`/`getAPI`: warianty modelu, które sprawdza funkcja drivera; L3 sprawdza drogę strona → koperta na kształcie z pomiaru.
- Zmiana stanu (`pause`, `pagehide`/`pageshow`, przejście na `/browse`, ekran błędu i `limit` na `/watch`), heartbeat 30 s, sesja, która poznaje tytuł później, następny odcinek w tym samym dokumencie, fakt `media`: wymagają zegara strony, zmiany dokumentu albo mediów; L3 sprawdza pierwszy fakt.
- `/browse`, modal i `/title` z `<video>` podglądu bez faktu: brama adresu w `playbackInfo`, sprawdzona w L2.

## Verification

**Commands:**
- `npm ci`, `npm run contracts` i `npm run build:page` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.17-dev-edge.vitest.json"` w `web/` -- expected: kod 0, wszystkie przypadki `passed`, 0 `skipped`; zapisać czas i liczbę testów.
- `node ../tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.17-dev-edge.vitest.json` w `web/` -- expected: kod 0, liczby z AC 1, brak `L3 FIXTURE-UNKNOWN`.
- AC 2 i AC 3 (raz każde, po commicie kodu): zmiana w kopii roboczej, bieg z AC, potem `git checkout -- web/page/edge/netflix-playback.edge.test.ts` i ten sam bieg jeszcze raz -- expected: pierwszy bieg kod ≠ 0 z komunikatem z AC, drugi kod 0; `git status` czysty po cofnięciu.
- `npm run typecheck` i `npm test` w `web/` (albo w bramce) -- expected: kod 0.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.17` -- expected: `GATE PASS`; najwyżej dwa pełne biegi bramki w etapie dev; jedyny pełny bieg `dotnet test` z `--filter "Category!=Desktop"`; zapisać czas kroku `npm-test-edge` i całej bramki, linie `RUNNER vitest-edge`, `RUNNER node`, `DOTNET`, `MAP`, `EDGE`. Gdy bieg nie skończy się w limicie czasu sesji, AC 4 czeka na bramkę scalenia Epic Leada, a plan to mówi. Przy `FAIL gate-mutex` albo `gate-logdir`: could-not-run, bieg jeszcze raz z nowym `-Ref`.
- Po biegach: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git diff --stat f37c99967b988ec9ba9fc2b28f2c335b1a8a717b` -- expected: tylko pliki z AC 5.
- Każdy pełny bieg testów (`npm run test:edge`, `npm test`, `dotnet test`, bramka): całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.17-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-playback.ps1` krok 2 (pierwszy fakt prawdziwego odcinka wobec modelu sesji `watch…`) i krok 5 (prawdziwy film) na koncie: `not-applicable`, powód `live checks off`. Odtwarzanie DRM, żywy odtwarzacz, Edge z oknem, konto Netflix, aplikacja: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` to L3 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11, commit `f37c99967b988ec9ba9fc2b28f2c335b1a8a717b`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `git merge-base --is-ancestor f37c99967b988ec9ba9fc2b28f2c335b1a8a717b HEAD` kod 0; gałąź `ticket/4.17-l3-netflix-fakty-odtwarzania-z-modelu-odtwarzacza`; drzewo czyste.
- `npm ci` kod 0 (`4.17-plan-npmci.log`); `npm run contracts` kod 0 (`4.17-plan-contracts.log`); `npm run build:page` kod 0 (`4.17-plan-build.log`).
- Sonda 1 (plik tymczasowy `web/page/edge/zz-probe-417.edge.test.ts`, usunięty, poza gitem; `git status` czysty): `npx vitest run --config vitest.edge.config.ts page/edge/zz-probe-417.edge.test.ts` kod 0, 4 przypadki, 8,4 s (`4.17-plan-probe-1.log`). Wyniki: skrypt esbuild z `player-model.fixture.ts` (3103 bajty, 4–27 ms) przez `Page.addScriptToEvaluateOnNewDocument` przed `openFixture`: `typeof window.netflix` = `object`, globalna nazwa IIFE nieobecna. `watch.html`: `screen` `{watch, root:false}`; `<video>` przed bodźcem `paused: true`, `readyState: 0`, `currentTime: 0`, `duration: NaN`, 0 faktów `playback`. Po bodźcu jedna koperta `{v:1, type:'playback', id:null}`: odcinek pod `/watch/<SERIES_ID>` = `{title:'Serial z modelu', kind:'episode', videoId:EPISODE_ID, seriesId:SERIES_ID, season:1, episode:2, lastInSeason:false, state:'playing', position:42.5, duration:3000}`; film = `{title:'Film z modelu', kind:'film', videoId:FILM_ID, seriesId:null, season:null, episode:null, lastInSeason:null, state:'playing', position:42.5, duration:3000}`; kopia z pierwszym odcinkiem: `videoId` tego odcinka, `episode: 1`. Bez bodźca: 0 faktów po 3 s (tylko sonda; przypadek nie czeka na czas). `run.errors` puste wszędzie. Czas przypadku z Edge 1,0–1,7 s.
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.17-plan-edge.vitest.json"`: kod 0, 90 s, 7 plików, 96 testów `passed`, 0 czerwonych (`4.17-plan-test-1.log`). `node ../tools/l3-fixture-cases.mjs`: kod 0; `browse-progress-row` 5, `browse` 10, `error` 5, `limit` 2, `login` 4, `modal` 7, `profiles` 5, `search` 4, `title` 4, `watch-audio-subtitle` 5, `watch-bar` 4, `watch-episodes` 4, `watch-next-episode` 2, `watch-series-end` 2, `watch-skip-intro` 3, `watch-speed` 3, `watch-still-watching` 2, `watch-volume` 3, `watch` 2.
- Edge po biegach: liczba procesów `msedge.exe` z `ms-l3-edge-*` = 0.
- Grep `82000102` na bazie (bez `node_modules`): `player-model.fixture.ts`, `playback.test.ts` i dwa pliki ticketu w `_bmad-output/`.
- `dotnet test` i `npm test`: nie uruchomione w etapie plan (bez zmian kodu); biegną w bramce etapu dev.

**Record of the dev stage (ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Baza: `git merge-base --is-ancestor f37c99967b988ec9ba9fc2b28f2c335b1a8a717b HEAD` kod 0. Kod commitowany jako `8519da9abf0079f37931469e2cd873277355288f` (gałąź `ticket/4.17-l3-netflix-fakty-odtwarzania-z-modelu-odtwarzacza`). Plik `_bmad/custom/config.user.toml` skopiowany z głównego checkoutu (git-ignored, bez niego `tickets.py find` nie ma aktywnej inicjatywy).
- `npx vitest run --config vitest.edge.config.ts page/edge/netflix-playback.edge.test.ts` na commicie przed zmianą: kod 0, 5 przypadków `passed`, 4,1 s (`4.17-dev-test-1.log`).
- AC 1: `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.17-dev-edge.vitest.json"` na `8519da9`: kod 0, 97 s, 8 plików, 101 testów `passed`, 0 `skipped`, 0 czerwonych (`4.17-dev-test-2.log`). `node ../tools/l3-fixture-cases.mjs`: kod 0, `watch.html` executed=5, pozostałe 18 plików bez zmian (`browse-progress-row` 5, `browse` 10, `error` 5, `limit` 2, `login` 4, `modal` 7, `profiles` 5, `search` 4, `title` 4, `watch-audio-subtitle` 5, `watch-bar` 4, `watch-episodes` 4, `watch-next-episode` 2, `watch-series-end` 2, `watch-skip-intro` 3, `watch-speed` 3, `watch-still-watching` 2, `watch-volume` 3), bez `L3 FIXTURE-UNKNOWN` (`4.17-dev-l3cases.log`).
- AC 2 (mutacja: literał `EPISODE_ID` w komentarzu pliku, po commicie): `-t "no second copy"` kod 1, komunikat `a second copy of the episode id is in: web/page/edge/netflix-playback.edge.test.ts` (`4.17-dev-mut-ac2-red.log`); po `git checkout --` kod 0 (`4.17-dev-mut-ac2-green.log`); `git status` czysty (poza planem).
- AC 3 (mutacja: `start` odcinka z `FILM_ID, movie`): kod 1, przypadek odcinka czerwony, komunikat `kind: expected "episode", got "film"` i `videoId: expected "82000102", got "81000001"` (`4.17-dev-mut-ac3-red.log`); po `git checkout --` kod 0, 5 `passed` (`4.17-dev-mut-ac3-green.log`).
- AC 4, bieg 1: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.17` na `8519da9`: `GATE FAIL`, kod 1, 1165 s (`4.17-dev-test-3.log`). Czerwony test: `MediaStation.Core.Tests.MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden` (`TimeoutException: Timed out waiting for the second window fact`; test C# bez związku ze zmianą, bieg pod obciążeniem bramki, DW-463). Ta sama klasa osobno: `dotnet test --project tests/MediaStation.Core.Tests --filter "FullyQualifiedName~MoonlightAppModeLoopTests&Category!=Desktop"` kod 0, 3 `passed` (`4.17-dev-test-4.log`). Pozostałe kroki biegu 1 zielone, `RUNNER vitest-edge passed=101 failed=0 skipped=0`.
- AC 4, bieg 2: `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.17-2` na `8519da9`: `GATE PASS`, kod 0, 1147 s (`4.17-dev-test-5.log`): `DOTNET passed=6367 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3775 failed=0`, `RUNNER vitest passed=2476 failed=0`, `RUNNER vitest-edge passed=101 failed=0 skipped=0`, `RUNNER node passed=115 failed=0`, `RUNNER selftest passed=5120 failed=0`, `RUNNER check passed=1410 failed=0 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `EDGE version=158.0.4370.61`, `MAP covered=2 live-only=252 gap=31`; `npm-typecheck` 2,2 s, `npm-test` 17,1 s, `dotnet-test` 135,0 s (`--filter "Category!=Desktop"`), `npm-test-edge` 95,8 s. Dwa pełne biegi bramki, limit z briefu.
- Edge po biegach: procesy `msedge.exe` z `ms-l3-edge-*` = 0.
- Live (not-applicable: live checks off): `tools/check-netflix-playback.ps1` kroki 2 i 5, DRM, żywy odtwarzacz, Edge z oknem, konto Netflix, aplikacja: `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `f37c99967b988ec9ba9fc2b28f2c335b1a8a717b`, 2026-12-11.

- Plan sprawdzony wobec standardu „Ready for Development”: zadanie z plikiem i działaniem, AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, Vitest i bramki, bez TBD.
- Sonda 1 na bazie w headless Edge na fixture'ach (plik tymczasowy, usunięty; `git status` czysty): skrypt esbuild z `player-model.fixture.ts` przez `Page.addScriptToEvaluateOnNewDocument` daje stronie model; po bodźcu `<video>` (własności elementu i `playing`, bez strumienia) runtime wysyła jeden fakt `playback` odcinka i filmu zgodny z modelem; kopia z innym id odcinka daje inne `videoId` i `episode`. Bez bodźca brak faktu. Błędu drivera nie znaleziono.
- Test bazowy: `npm run test:edge` kod 0 (96 passed, 90 s, `4.17-plan-test-1.log`). Kod produktu bez zmian.
- Czas bramki: szacunek ok. +5 s (`npm-test-edge`: 3 starty Edge); pomiar robi dev.
- Zamknięcie pozycji mapy (zapis w planie; mapę zmienia ticket 14): `check-netflix-playback#2` przypadek 1, `#5` przypadek 2 (Design Notes).
- Brak tekstu AD (do `Open`, bez zmiany AD): AD-19 nie mówi o modelu odtwarzacza wstrzykniętym przez przypadek L3 (skrypt testu przez `Page.addScriptToEvaluateOnNewDocument` przed bundlem, zbudowany z modułu testowego L2) ani o stanie `<video>` ustawionym w stronie bez strumienia; „inne `Runtime.evaluate` harnessu służą tylko do asercji” (znana luka bodźców w stronie z 4.9–4.16).
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.

### Dev stage (bmad-build-auto, route full, review thorough), 2026-12-11, ALDER (B760 Pro RS/D4, Windows 11 Home)

Status: built.

- Summary: nowy plik `web/page/edge/netflix-playback.edge.test.ts` daje stronie `watch.html` model odtwarzacza z `player-model.fixture.ts` (skrypt esbuild przez `Page.addScriptToEvaluateOnNewDocument` przed bundlem) i sprawdza pierwszy fakt `playback` z bindingu: odcinek pod adresem serialu (`check-netflix-playback#2`), film (`#5`), kopię modelu z innym id odcinka (verify 2) i skan braku drugiej kopii wartości `EPISODE_ID` (verify 3, dwa przypadki bez Edge). Driver, runtime, model, harness, `tools/cdp.mjs`, `run-gates.ps1` i mapa bez zmian.
- Files: `web/page/edge/netflix-playback.edge.test.ts` (nowy, 5 przypadków; commity 8519da9abf0079f37931469e2cd873277355288f i ed9375aff15f3aa21561a02b5eb4eada8cf1321d), ten plan.
- Review: 4 soczewki (blind-hunter 11 uwag, edge-case-hunter 7, verification-gap 0, intent-alignment bez uwag, tylko odczyty). Patche: 2 (oba `low`: asercja `videoId` z sesji w przypadku 3; ostrzejsze sprawdzenie nazw pól). Odroczone: 0. Odrzucone: 13 wierszy w Review Triage Log (głównie `low` bez realnej szkody albo poprawka edytowałaby plan).
- `followup_review_recommended: false`: patche to dwa `low`, żaden `high`, mniej niż dwa `medium`.
- Verification: patrz zapis etapu dev w `## Verification`: `test:edge` 101 `passed` 0 `skipped` (przed i po patchach, 97 s i 94 s), mutacje AC 2 i AC 3 czerwone i po cofnięciu zielone, `GATE PASS` w drugim biegu (1147 s; pierwszy bieg `FAIL` na teście C# `MoonlightAppModeLoopTests.A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden`, timeout; zielony osobno i w drugim biegu). Po patchach bramki nie powtórzono (limit dwóch pełnych biegów; patch dotyka tylko przypadku 3 tego pliku, a `test:edge` jest zielony na commicie ed9375a). Wszystkie pozycje żywe: `not-applicable`, powód `live checks off`.
- Przyrost czasu bramki: `npm-test-edge` 99,4 s i 95,8 s wobec 92,4 s w 4.11: +3 do +7 s; `selftests` bez zmian. Cała bramka 1165 s i 1147 s.
- Residual risks: przypadki 1–3 zakładają, że `<video>` bez strumienia przyjmie własności i zdarzenie `playing` (potwierdzone w headless Edge 158.0.4370.61); niestabilny pod obciążeniem test C# `MoonlightAppModeLoopTests` (kształt DW-434 i DW-463) może zaczerwienić bramkę scalenia. Brak tekstu AD-19 o modelu odtwarzacza wstrzykniętym przez przypadek L3 i o stanie `<video>` ustawionym w stronie: do `Open`, bez zmiany AD.
