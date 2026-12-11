---
title: 'Harness L3: pokrycie z plików otwartych i zdjęcie metryk po openShell'
type: bugfix
ticket: '23'
created: '2026-12-11'
status: ready-for-dev
baseline_revision: '7b9e4541783504b8d974ad69c2a148cf2bc4c5df'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [multiple-goals]
deferred: []
---

<intent-contract>

## Intent

**Problem:** D8: `fixtureCase` zapisuje w `meta.fixtures` pliki z argumentu `files`, a ciało przypadku otwiera to, co poda `start('<plik>')`. Przypadek z deklaracją `['watch-volume.html']`, który otwiera `watch.html`, liczy się jako pokrycie `watch-volume.html`. D9: `openShell` ustawia `Emulation.setDeviceMetricsOverride` (1920×1080), a `openFixture` go nie zdejmuje; następny fixture w tym samym biegu Edge ma okno Shella (retro epic-kontrakt-strony-headless, R4, D8, D9).

**Approach:** Harness zapisuje nazwę każdego pliku fixture'u, którego dokument podał przez `Fetch.fulfillRequest`. `fixtureCase` po ciele przypadku porównuje deklarację z tą listą i daje FAIL z nazwą pliku, którego harness nie podał. `openFixture` zdejmuje nadpisanie metryk, gdy wcześniejszy `openShell` w tym biegu je ustawił.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone 2026-12-11: `ALDER`, `B760 Pro RS/D4`). Live checks off, verification stage off.
- Liczby `passed` po zmianie nie są mniejsze od bazy z 2026-12-11 (commit `7b9e4541783504b8d974ad69c2a148cf2bc4c5df`, `## Verification`); `npm run test:edge` ma 0 `failed` i 0 `skipped`.
- Kod L3 przechodzi `npm run typecheck` (projekt `web/tsconfig.edge.json` z 4.22): nowe pola i funkcje mają typy, bez `any` w nowych sygnaturach.
- Jeden Edge na przypadek, jak dziś. Nowe testy startują po jednym Edge.
- Pliki są CRLF. Edytuj narzędziem PowerShell albo skryptem w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie (AGENTS.md, „Known pitfalls”).
- Nowy wpis DW dostaje placeholder `DW-NEW-4.23-<k>` (k od 1) w nagłówku i w każdym odwołaniu.

**Never:**
- Nowa ścieżka, którą harness podaje przez `Fetch` (AD-19, `architecture-mediastation.md:1077`: dokument fixture'u i arkusz układu idą przez `Fetch.fulfillRequest`, każde inne żądanie strony dostaje `Fetch.failRequest`).
- Jeden Edge na suitę, zmiana liczby Edge na przypadek.
- Zmiana `tools/check-checks-module.ps1`, `tools/cdp.test.mjs`, `tools/cdp.mjs`, `tools/cdp.d.mts`, tabeli celów (4.20, 4.21), `tools/run-gates.ps1`, `.github/workflows/*.yml`, ADR, architektury, `tools/coverage-map.json`.
- Wpis DW-410 (budżet bramki, limity). Teksty starszych wpisów DW.
- `oversized` w `warnings`. Scalanie gałęzi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Deklaracja = otwarty plik | `fixtureCase(['watch.html'], ...)`, ciało otwiera `watch.html` | przypadek zielony | — |
| Deklaracja ≠ otwarty plik (D8) | kopia przypadku w pamięci: deklaracja `['watch-volume.html']`, ciało otwiera `watch.html` | FAIL; komunikat ma `watch-volume.html` (niepodany) i `watch.html` (podany) | — |
| Ciało rzuca błąd | ciało przypadku rzuca przed otwarciem fixture'u | wynik to błąd ciała, nie błąd deklaracji | — |
| Plik czytany z dysku, nie otwarty | 3 przypadki z dwoma plikami (Code Map) | deklarują tylko plik otwarty; drugi plik w `reads` | z `MS_FIXTURE_DIR` bez pliku z `reads` przypadek nie powstaje (jak dziś) |
| `openShell`, potem `openFixture` (D9) | jeden bieg: `openFixture`, pomiar, `openShell`, `openFixture`, pomiar | drugi pomiar `[innerWidth, innerHeight, devicePixelRatio]` = pierwszy, a nie `[1920, 1080, 1]` | — |
| `openFixture` bez wcześniejszego `openShell` | każdy dzisiejszy przypadek | brak polecenia `Emulation.clearDeviceMetricsOverride` | — |

</intent-contract>

## Code Map

- `web/page/edge/harness.ts` -- `OpenFixtureOptions` (l.42-53); `EdgeRun` (l.99-141); stan biegu w `launchEdge`: `fixture` (l.334: `{ url, body, sheetUrl, css }`), `shell` (l.336), `initScriptId` (l.337); handler `Fetch.requestPaused` (l.497-533): dokument fixture'u to `served` z `resourceType === 'Document'` i `url === fixture.url` (l.502-503); `openFixture` (l.618-639, komentarz l.632-633); `dropInitScript` (l.642-646); `openShell` (l.680-693, `Emulation.setDeviceMetricsOverride` l.688); obiekt biegu (l.762). Nagłówek pliku (l.1-20) opisuje, co harness podaje.
- `web/page/edge/fixture-cases.ts` -- `hasFiles` (l.20-23), `fixtureSuite` (l.26-28), `fixtureCase` (l.31-37): `it(title, { meta: { fixtures: [...files] } }, ...)`; rozszerzenie `TaskMeta` (l.13-17, z 4.22). Nagłówek l.1-6.
- `web/page/edge/netflix-browsing.edge.test.ts:154-155` -- suita i przypadek `['profiles.html', 'browse.html']`; otwiera `profiles.html`, a `browse.html` czyta `bodyOf` z dysku (l.161, `bodyOf` l.72-77) i wstawia w stronę skryptem.
- `web/page/edge/netflix-detail.edge.test.ts:255-256` -- `['modal.html', 'watch-audio-subtitle.html']`; otwiera `modal.html`, `watch-audio-subtitle.html` z `bodyOf` (l.260). `:292-293` -- `['browse.html', 'modal.html']`; otwiera `browse.html`, `modal.html` z `textOf` (l.299). `textOf`/`bodyOf` l.84-93.
- Pozostałe przypadki (badanie 2026-12-11, 91 przypadków w 6 plikach `netflix*.edge.test.ts`): deklaracja = otwarte pliki; `netflix.edge.test.ts:122` deklaruje dwa pliki i otwiera oba (l.124, l.127); `netflix.edge.test.ts:104` otwiera `browse.html` z kopii folderu (`fixturesDir`), nazwa pliku ta sama; przypadki `error.html` (`netflix-errors.edge.test.ts:297`, `:318`) dostają dokument dwa razy (przeładowanie). `harness.edge.test.ts`, `shell-long-title.edge.test.ts`, `fixture-coverage.edge.test.ts` nie używają `fixtureCase`.
- Czytelnicy `meta.fixtures` (bez zmian): `web/page/edge/collect-fixture-cases.mjs:35`, `fixture-coverage.edge.test.ts:84-106` (każdy plik `screens.json` ma przypadek; `browse.html`, `modal.html`, `watch-audio-subtitle.html` mają też przypadki jednoplikowe), `tools/l3-fixture-cases.mjs:22-39`, `tools/l3-mutation.test.mjs` (biegi z `MS_FIXTURE_DIR`; nie dotykają 3 przypadków z dwoma plikami).
- `web/page/edge/harness.edge.test.ts` -- miejsce nowych testów; wzór: `run`, `newRoot`, `afterEach` (l.17-34), `REPO_FIXTURES` (l.15). `shell-long-title.edge.test.ts:259` sprawdza `[innerWidth, innerHeight, devicePixelRatio]` po `openShell` (nadpisanie zostaje kontraktem `openShell`, plan 4.15 N1).
- `web/shell/src/stage.ts` -- `STAGE_WIDTH`, `STAGE_HEIGHT` (harness je importuje, l.28).

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/edge/harness.ts` -- `fixture` dostaje pole `file`; przy decyzji `fulfill` dla dokumentu fixture'u harness dopisuje `fixture.file` do `EdgeRun.servedFixtures: string[]` (nowe pole, w kolejności podania) i do dziennika modułu; eksport `takeServedFixtures(): string[]` zwraca kopię dziennika modułu i go czyści -- D8: harness zapisuje pliki podane przez `Fetch`
- [ ] `web/page/edge/harness.ts` -- stan `metricsOverride` (boolean): `openShell` ustawia go po `Emulation.setDeviceMetricsOverride`; `openFixture` po `dropInitScript()` i przed `Page.addScriptToEvaluateOnNewDocument` wysyła `Emulation.clearDeviceMetricsOverride` (z `callLimit`) tylko wtedy, gdy stan jest ustawiony, potem go zeruje; komentarz `openFixture` i nagłówek pliku mówią, że `openFixture` zdejmuje skrypt i nadpisanie metryk wcześniejszego `openShell` -- D9
- [ ] `web/page/edge/fixture-cases.ts` -- `fixtureCase(files, title, fn, options?: { reads?: readonly string[] })`: `hasFiles` sprawdza `files` i `reads`; `meta.fixtures` = tylko `files`; ciało w eksportowanej funkcji `runFixtureCase(files, fn, context)`: `takeServedFixtures()` przed `fn`, po `fn` drugi `takeServedFixtures()`; każdy plik z `files`, którego nie ma na liście, daje błąd z nazwą każdego takiego pliku i z listą podanych plików; błąd `fn` przechodzi bez zmian; nagłówek: przypadek pokrywa plik tylko wtedy, gdy harness podał jego dokument, `reads` to pliki czytane z dysku -- D8
- [ ] `web/page/edge/netflix-browsing.edge.test.ts` (l.155), `web/page/edge/netflix-detail.edge.test.ts` (l.256, l.293) -- `fixtureCase` deklaruje tylko plik otwarty; drugi plik idzie do `reads`; `fixtureSuite` i ciała bez zmian -- te 3 przypadki nie mogą być czerwone po zmianie D8 (Design Notes)
- [ ] `web/page/edge/harness.edge.test.ts` -- nowy `describe` z trzema przypadkami, każdy z jednym Edge (`launchEdge({ tempRoot: newRoot() })`, `fixturesDir: REPO_FIXTURES`): (1) `takeServedFixtures()` na starcie (czyści dziennik po wcześniejszych przypadkach pliku), potem `openFixture` `browse.html` i `modal.html`: `servedFixtures` to `['browse.html', 'modal.html']`, `takeServedFixtures()` zwraca te nazwy, a drugie wywołanie `[]`; (2) próba ujemna D8: `runFixtureCase(['watch-volume.html'], ...)` z ciałem, które otwiera `watch.html`, odrzuca z komunikatem z `watch-volume.html`; `runFixtureCase(['watch.html'], ...)` z tym samym ciałem przechodzi; ciało, które rzuca, odrzuca z własnym błędem; (3) D9: `openFixture`, pomiar `[innerWidth, innerHeight, devicePixelRatio]`, który nie jest `[STAGE_WIDTH, STAGE_HEIGHT]` w szerokości i wysokości; `openShell({ bridge })` z krótkim skryptem bez transportu, pomiar `[STAGE_WIDTH, STAGE_HEIGHT, 1]`; `openFixture`, pomiar równy pierwszemu; `errors` puste -- Verify 1 i 2
- [ ] ten plan -- komendy, kody wyjścia, commit, liczby `passed` i czas kroku `npm-test-edge` w `## Implementation Notes` i `## Verification`; logi pełnych biegów w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.23-dev-test-<k>.log` z nazwami czerwonych testów

**Acceptance Criteria:**
- Given drzewo po zmianie, when biegnie `npm run test:edge`, then 0 failed, 0 skipped, a `passed` = 106 (liczba odniesienia z `## Verification`) + 3 nowe przypadki D8 i D9 z `harness.edge.test.ts` = 109.
- Given kopia przypadku w pamięci z deklaracją `['watch-volume.html']`, która otwiera `watch.html`, when biegnie `runFixtureCase`, then wynik jest czerwony, a komunikat ma `watch-volume.html`.
- Given jeden bieg Edge z `openShell`, potem `openFixture`, when test mierzy okno, then wymiary są wymiarami fixture'u sprzed `openShell`, a nie 1920×1080.
- Given `npm run typecheck`, `npm test` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, when biegną po zmianie, then kod 0, 0 failed, `passed` nie mniejsze od bazy.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23`, then `GATE PASS`, `CHECKS … deferred=0`, a czas `npm-test-edge` jest w planie.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-12-11 (auto), Plan 4.23): 3 przypadki z dwoma plikami (Code Map) otwierają jeden plik, a drugi czytają z dysku i wstawiają w stronę skryptem. Po zmianie D8 są czerwone. Wybór: deklarują tylko plik otwarty; drugi plik idzie do nowej opcji `reads`, która tylko wymaga pliku w folderze (`hasFiles`) i nie wchodzi do `meta.fixtures`. Powód: ticket każe liczyć pliki podane przez `Fetch`, a AD-19 (`architecture-mediastation.md:1077`) daje przez `Fetch` stronie fixture'u tylko dokument i arkusz; każde inne żądanie strony dostaje `failRequest`. Nowa ścieżka dla drugiego pliku wymagałaby zmiany AD-19. Bez `reads` świeży zrzut bez drugiego pliku dałby czerwony `ENOENT` zamiast „brak przypadku” (`fixture-cases.ts:4-6`, AD-20). Koszt: raport `tools/l3-fixture-cases.mjs` ma po jednym przypadku mniej dla `browse.html`, `modal.html` i `watch-audio-subtitle.html`; każdy z nich ma przypadki jednoplikowe, więc `fixture-coverage.edge.test.ts` zostaje zielony. Odrzucone: podanie drugiego pliku przez `Fetch` (zmiana AD-19) i zapis odczytu z dysku jako „podany” (ticket mówi „przez `Fetch`”).
- Decision (2026-12-11 (auto), Plan 4.23): D9 naprawia `openFixture` (wariant pierwszy ticketu), nie `openShell`. Nadpisanie jest kontraktem `openShell` (`EdgeRun.openShell`, `shell-long-title.edge.test.ts:259`; plan 4.15 N1). `Emulation.clearDeviceMetricsOverride` idzie tylko po `openShell`, więc dzisiejsze przypadki wysyłają te same polecenia co przedtem.
- Dziennik modułu: `fixtureCase` nie ma dostępu do biegu (bieg robi `start` w ciele przypadku), więc harness trzyma też listę na poziomie modułu. Vitest L3 biegnie plik po pliku (`fileParallelism: false`), a przypadki pliku jeden po drugim, więc dziennik czyszczony na starcie przypadku ma tylko pliki tego przypadku. Porównanie po nazwie pliku (opcja `file` z `openFixture`), nie po ścieżce: przypadek z kopią folderu (`netflix.edge.test.ts:104`) zostaje zielony.
- Kształt błędu (wzór): `fixture case declares files that the harness did not serve: watch-volume.html (served: watch.html)`.

## Verification

Baza (2026-12-11, ALDER, commit `7b9e4541783504b8d974ad69c2a148cf2bc4c5df`, przed zmianą; logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`):

| Komenda (w `web/` dla npm) | Kod | Wynik | Log |
|---|---|---|---|
| `npm ci` | 0 | — | `4.23-plan-npm-ci.log` |
| `npm run contracts` | 0 | — | `4.23-plan-contracts.log` |
| `npm run typecheck` | 0 | `tsc -p tsconfig.json && tsc -p tsconfig.edge.json` | `4.23-plan-typecheck.log` |
| `npm test` | 0 | 64 pliki, 2477 passed, 0 failed | `4.23-plan-test-1.log` |
| `npm run build:shell` | 0 | — | `4.23-plan-build-shell.log` |
| `npm run test:edge` | 1 | 9 plików, 106 testów: 24 passed, 82 failed, 866 s; brak linii `EDGE version=` | `4.23-plan-test-2.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) | 0 | 6377 succeeded, 0 failed, 0 skipped | `4.23-plan-test-3.log` |

Czerwone testy w bazie: tylko w `npm run test:edge` (`4.23-plan-test-2.log`): 82 przypadki, które startują Edge, każdy z tym samym błędem `Edge exited (code 0) before DevToolsActivePort appeared: C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe` (pliki: `netflix-watch`, `netflix-browsing`, `netflix-detail`, `netflix-errors`, `netflix-playback`, `netflix`, `shell-long-title`, `harness` `.edge.test.ts`). Zielone są tylko 24 przypadki bez Edge. Kod jest ten sam co w 4.22 (106 passed, `EDGE version=158.0.4370.61`, ten sam dzień rano), więc to stan środowiska ALDER w chwili biegu (Edge `158.0.4370.61`), nie kod. Plan nie bada tego dalej (brief: decyduje Ticket Lead). Liczba odniesienia dla `test:edge` to 106 passed (4.22, ta sama lista testów: 9 plików, 106 testów w tym biegu).

Próba planu dla D9 (rozmiar okna headless Edge przed `openShell` i po nim) nie biegła z tego samego powodu. Test D9 z Tasks ma więc w sobie warunek, że pierwszy pomiar nie jest 1920×1080; bez niego test nic nie dowodzi.

**Commands:**
- `npm ci`, `npm run contracts`, potem `npm run typecheck` (w `web/`) -- expected: kod 0, dwa `tsc`
- `npm test` (w `web/`) -- expected: kod 0, `passed` równe bazie
- `npm run build:shell`, potem `npm run test:edge` (w `web/`) -- expected: kod 0, 0 failed, 0 skipped, 109 passed, linia `EDGE version=`. Gdy start Edge daje dalej `Edge exited (code 0) before DevToolsActivePort appeared` (jak w bazie), to stan środowiska: zapisz go z logiem, nie obchodź go w kodzie
- `dotnet test` i `npm test`: odniesienie 6377 i 2477 passed (baza wyżej)
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) -- expected: kod 0, 0 failed, `succeeded` równe bazie
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23` -- expected: kod 0, `GATE PASS`, `CHECKS … deferred=0`. Bramka trwa ok. 1160 s: uruchom ją w tle i daj jej co najmniej 45 min; najwyżej dwa pełne biegi w całej budowie. `FAIL gate-mutex` albo `gate-logdir` to could-not-run: uruchom później z nowym `-Ref` (np. `4.23-b`), bez wpisu DW.
- `git diff --stat 7b9e4541783504b8d974ad69c2a148cf2bc4c5df` -- expected: tylko pliki z Tasks; bez zmian końców linii w całych plikach

Uwagi do środowiska: świeży worktree potrzebuje `npm ci` i `npm run contracts` przed `typecheck`, `npm test` i `test:edge`, i `npm run build:shell` przed `test:edge`. `tickets.py find` nie działa w nowym worktree: użyj `tools/tickets-sync.py` z folderem epiki.

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna, Edge z oknem, konta Netflix ani żywego checku `tools/check-*`. Headless Edge na fixture'ach w `npm run test:edge` to nie żywy check (AD-18, AD-19).

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `4.23 full. Halt after planning.`). Ran on ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `dancing-tower`, gałąź `ticket/4.23-harness-l3-pokrycie-z-plikow-otwartych`, baza `7b9e4541783504b8d974ad69c2a148cf2bc4c5df` (`git merge-base --is-ancestor` kod 0).
- Route `full` (pinned), risk `medium` (z ticketu; badanie go nie podnosi: zmiana harnessu L3 i 3 deklaracji przypadków, bez zmian produktu). `warnings: [multiple-goals]`: D8 i D9 to dwie niezależne poprawki w jednym tickecie (ticket je łączy; bez podziału).
- Decyzje `(auto)` w Design Notes: (1) 3 przypadki z dwoma plikami deklarują tylko plik otwarty, drugi plik w nowej opcji `reads` (bez nowej ścieżki `Fetch`, bez zmiany AD-19); (2) D9 naprawia `openFixture`, nadpisanie zostaje kontraktem `openShell`.
- Baza: `typecheck` 0, `npm test` 2477 passed, `dotnet test` 6377 succeeded; `npm run test:edge` czerwony: 82 z 106 testów (każdy start Edge: `Edge exited (code 0) before DevToolsActivePort appeared`), 24 passed. To stan środowiska ALDER w chwili biegu; plan go nie bada (decyduje Ticket Lead). Próba D9 nie biegła z tego powodu.
- `followup_review_recommended: false` (ustawia go tylko step-04). Nowych wpisów DW brak. Brak brakującego zapisu AD: wybrany wariant D8 mieści się w AD-19 (`architecture-mediastation.md:1077`).