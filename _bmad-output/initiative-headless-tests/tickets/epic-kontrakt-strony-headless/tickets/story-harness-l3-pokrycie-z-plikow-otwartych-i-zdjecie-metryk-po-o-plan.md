---
title: 'Harness L3: pokrycie z plików otwartych i zdjęcie metryk po openShell'
type: bugfix
ticket: '23'
created: '2026-12-11'
status: built
baseline_revision: '7b9e4541783504b8d974ad69c2a148cf2bc4c5df'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [multiple-goals]
deferred:
  - id: DW-NEW-4.23-1
    summary: 'Niestabilny test A_closed_port_is_a_network_error (zajęty port)'
    evidence: '4.23-dev-test-4.log'
    location: 'MediaStation.App.Tests.HttpUpdateTransportTests'
    severity: low
---

<intent-contract>

## Intent

**Problem:** D8: `fixtureCase` zapisuje w `meta.fixtures` pliki z argumentu `files`, a ciało przypadku otwiera to, co poda `start('<plik>')`. Przypadek z deklaracją `['watch-volume.html']`, który otwiera `watch.html`, liczy się jako pokrycie `watch-volume.html`. D9: `openShell` ustawia `Emulation.setDeviceMetricsOverride` (1920×1080), a `openFixture` go nie zdejmuje; następny fixture w tym samym biegu Edge ma okno Shella (retro epic-kontrakt-strony-headless, R4, D8, D9).

**Approach:** Harness zapisuje nazwę każdego pliku fixture'u, którego dokument podał przez `Fetch.fulfillRequest`. `fixtureCase` po ciele przypadku porównuje deklarację z tą listą i daje FAIL z nazwą pliku, którego harness nie podał. `openFixture` zdejmuje nadpisanie metryk, gdy wcześniejszy `openShell` w tym biegu je ustawił.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone 2026-12-11: `ALDER`, `B760 Pro RS/D4`). Live checks off, verification stage off.
- Liczby `passed` po zmianie nie są mniejsze od bazy z 2026-12-11 (commit `7b9e4541783504b8d974ad69c2a148cf2bc4c5df`, `## Verification`); `npm run test:edge` ma 0 `skipped`, a `failed` tylko w przypadkach czerwonych już w bazie (2 przypadki `modal.html`, `## Verification`).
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
- [x] `web/page/edge/harness.ts` -- `fixture` dostaje pole `file`; przy decyzji `fulfill` dla dokumentu fixture'u harness dopisuje `fixture.file` do `EdgeRun.servedFixtures: string[]` (nowe pole, w kolejności podania) i do dziennika modułu; eksport `takeServedFixtures(): string[]` zwraca kopię dziennika modułu i go czyści -- D8: harness zapisuje pliki podane przez `Fetch`
- [x] `web/page/edge/harness.ts` -- stan `metricsOverride` (boolean): `openShell` ustawia go po `Emulation.setDeviceMetricsOverride`; `openFixture` po `dropInitScript()` i przed `Page.addScriptToEvaluateOnNewDocument` wysyła `Emulation.clearDeviceMetricsOverride` (z `callLimit`) tylko wtedy, gdy stan jest ustawiony, potem go zeruje; komentarz `openFixture` i nagłówek pliku mówią, że `openFixture` zdejmuje skrypt i nadpisanie metryk wcześniejszego `openShell` -- D9
- [x] `web/page/edge/fixture-cases.ts` -- `fixtureCase(files, title, fn, options?: { reads?: readonly string[] })`: `hasFiles` sprawdza `files` i `reads`; `meta.fixtures` = tylko `files`; ciało w eksportowanej funkcji `runFixtureCase(files, fn, context)`: `takeServedFixtures()` przed `fn`, po `fn` drugi `takeServedFixtures()`; każdy plik z `files`, którego nie ma na liście, daje błąd z nazwą każdego takiego pliku i z listą podanych plików; błąd `fn` przechodzi bez zmian; nagłówek: przypadek pokrywa plik tylko wtedy, gdy harness podał jego dokument, `reads` to pliki czytane z dysku -- D8
- [x] `web/page/edge/netflix-browsing.edge.test.ts` (l.155), `web/page/edge/netflix-detail.edge.test.ts` (l.256, l.293) -- `fixtureCase` deklaruje tylko plik otwarty; drugi plik idzie do `reads`; `fixtureSuite` i ciała bez zmian -- te 3 przypadki nie mogą być czerwone po zmianie D8 (Design Notes)
- [x] `web/page/edge/harness.edge.test.ts` -- nowy `describe` z trzema przypadkami, każdy z jednym Edge (`launchEdge({ tempRoot: newRoot() })`, `fixturesDir: REPO_FIXTURES`): (1) `takeServedFixtures()` na starcie (czyści dziennik po wcześniejszych przypadkach pliku), potem `openFixture` `browse.html` i `modal.html`: `servedFixtures` to `['browse.html', 'modal.html']`, `takeServedFixtures()` zwraca te nazwy, a drugie wywołanie `[]`; (2) próba ujemna D8: `runFixtureCase(['watch-volume.html'], ...)` z ciałem, które otwiera `watch.html`, odrzuca z komunikatem z `watch-volume.html`; `runFixtureCase(['watch.html'], ...)` z tym samym ciałem przechodzi; ciało, które rzuca, odrzuca z własnym błędem; (3) D9: `openFixture`, pomiar `[innerWidth, innerHeight, devicePixelRatio]`, który nie jest `[STAGE_WIDTH, STAGE_HEIGHT]` w szerokości i wysokości; `openShell({ bridge })` z krótkim skryptem bez transportu, pomiar `[STAGE_WIDTH, STAGE_HEIGHT, 1]`; `openFixture`, pomiar równy pierwszemu; `errors` puste -- Verify 1 i 2
- [x] ten plan -- komendy, kody wyjścia, commit, liczby `passed` i czas kroku `npm-test-edge` w `## Implementation Notes` i `## Verification`; logi pełnych biegów w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.23-dev-test-<k>.log` z nazwami czerwonych testów

**Acceptance Criteria:**
- Given drzewo po zmianie, when biegnie `npm run test:edge`, then 0 skipped, 3 nowe przypadki D8 i D9 z `harness.edge.test.ts` są zielone, a czerwone są najwyżej 2 przypadki `modal.html` z bazy (`## Verification`): `passed` ≥ 104 + 3 = 107 (109, gdy te 2 są zielone jak w 4.22).
- Given kopia przypadku w pamięci z deklaracją `['watch-volume.html']`, która otwiera `watch.html`, when biegnie `runFixtureCase`, then wynik jest czerwony, a komunikat ma `watch-volume.html`.
- Given jeden bieg Edge z `openShell`, potem `openFixture`, when test mierzy okno, then wymiary są wymiarami fixture'u sprzed `openShell`, a nie 1920×1080.
- Given `npm run typecheck`, `npm test` i `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, when biegną po zmianie, then kod 0, 0 failed, `passed` nie mniejsze od bazy.
- Given gałąź z całą zmianą na ALDER, when biegnie `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23`, then `GATE PASS`, `CHECKS … deferred=0`, a czas `npm-test-edge` jest w planie; gdy bramka pada tylko na 2 przypadkach `modal.html` czerwonych w bazie, plan zapisuje to z logiem jako stan środowiska, a Ticket Lead decyduje.

## Implementation Notes

- Dev (2026-12-11, ALDER), implementacja w sesji, bez subagenta. Commity: `c689ff8128b0ac5bb2652f8fda4c0e0f315fd783` (zmiana), `bcb9b49e6845931c058920af8f8cb565798fa73d` (poprawki z review).
- Pliki: `web/page/edge/harness.ts` (`servedFixtures`, `takeServedFixtures`, `metricsOverride`), `fixture-cases.ts` (`runFixtureCase`, `reads`), `harness.edge.test.ts` (3 nowe przypadki; `withVariable` przeniesione na poziom pliku), `netflix-browsing.edge.test.ts` i `netflix-detail.edge.test.ts` (3 deklaracje z `reads`). Pliki zostały CRLF; edycje skryptem `4.23-dev-patch.mjs` w `mediastation-briefs\`.
- `fixtureCase` testuje drugi przypadek D8 przez zastępczy `it` (`vi.doMock('vitest')`, `vi.resetModules`): bez tego cofnięcie wywołania `runFixtureCase` w `fixtureCase` nie dawało czerwieni. Ta sama kontrola sprawdza wiersz macierzy o `MS_FIXTURE_DIR` i `reads`. Bez nowej opcji w API.
- Niespodzianka: czerwone przypadki `netflix-detail` zmieniają się z biegu na bieg (`## Verification`, „Wynik dev”). Zawsze ta sama asercja i te same liczby (pierścień na `add-to-my-list`, `top 571`, okno 746×483), także przed zmianą kodu i w bramce merge'a 4.20 na `master` o 09:18 (`4.20-merge-gate-2.log`). Ten ticket ich nie naprawia.
- Sesja Plan pracowała w tym worktree jeszcze po starcie dev (commit `a083e9af`, baza bez `__COMPAT_LAYER`); jej bieg `test:edge` i mój bieg bazy (`4.23-dev-test-1.log`) szły równolegle. Zostawiła w korzeniu pusty plik `moves` (09:20:08, przekierowanie z nazwy testu); usunąłem go.
- Dev próba 2 (2026-12-11, ALDER), polecenie Epic Leada: `git merge master` (`c237ae5a`, z 4.20 i 4.26) do gałęzi, commit scalenia `876ec9bf9fa1de10b6de18c67440103ef82b0951`. Dwa konflikty: `harness.edge.test.ts` (nasz `withVariable` i pomocniki 4.26 `SHEET_AT_BODY_PROBE`, `delaySheet` w tym samym miejscu; zostały oba) i `deferred-work.md` (DW-473 z `master` bez zmian, po nim DW-NEW-4.23-1). Poprawka 4.26 (skrypt po linku arkusza) i zmiany D8/D9 są w `harness.ts`; diff `harness.ts` i `harness.edge.test.ts` wobec `master` ma te same linie co przed scaleniem. Brak markerów konfliktu. Skrypt: `4.23-dev-2-resolve.mjs` w `mediastation-briefs\`. Nowego przejścia review nie uruchamiałem: scalenie nie zmienia kodu ticketu.

## Plan Change Log

## Review Triage Log

### 2026-12-11 — Review pass

- verdicts: 22 findings — high 0, medium 3, low 19, false 0, maybe-false 0
- findings:
  - `[medium]` `[patch]` (BH) Żaden test nie sprawdza, że `fixtureCase` woła `runFixtureCase`, ani że `reads` nie wchodzi do `meta.fixtures` — potwierdzone w kodzie; dodany test z zastępczym `it` (`bcb9b49e`).
  - `[low]` `[patch]` (BH) Żaden test nie pilnuje pierwszego `takeServedFixtures()` w `runFixtureCase` — potwierdzone; dodana asercja „plik podany przed przypadkiem się nie liczy”.
  - `[low]` `[reject]` (BH) Ciało przypadku po timeoucie może dopisać plik do dziennika następnego przypadku — tylko w biegu, który już jest czerwony, a `afterEach` zamyka Edge; poprawka to nowy stan (epoka).
  - `[low]` `[reject]` (BH) Plik jest zapisany przy decyzji `fulfill`, przed odpowiedzią `Fetch.fulfillRequest` — nieudane `fulfill` daje błąd otwarcia i wpis w `errors`, który sprawdza każdy przypadek; zapis przy decyzji każe Tasks.
  - `[low]` `[reject]` (BH) `tools/l3-fixture-cases.mjs` i test pokrycia dalej liczą deklaracje, także z przypadku czerwonego — błędna deklaracja czerwieni cały bieg; zmiana czytelników `meta` to nowy zakres kodu.
  - `[low]` `[reject]` (BH) Kontrola działa w jedną stronę (plik otwarty bez deklaracji, `files: []`) — zachowanie sprzed zmiany, żaden dzisiejszy przypadek go nie ma; poprawka to nowe reguły.
  - `[low]` `[reject]` (BH) Pliki z `reads` znikają z raportów — świadomy wybór z Design Notes; `meta.reads` to nowa powierzchnia.
  - `[low]` `[patch]` (BH) Porównanie jest po samej nazwie pliku, a komentarz tego nie mówi — dopisane w komentarzu `runFixtureCase`.
  - `[low]` `[patch]` (BH) Brak asercji, że `openShell` nic nie dopisuje do zapisu — dodana asercja w teście D9. Przeładowania bez osobnej asercji (bez znaczenia dla wyniku przypadku).
  - `[low]` `[reject]` (BH) `EdgeRun.servedFixtures` dubluje dziennik modułu — oba każe Tasks; poprawka to zmiana planu.
  - `[low]` `[patch]` (BH) Próba dodatnia `reads` przyjmowała każdy błąd i powtarzała `withVariable` — zastąpiona liczeniem rejestracji; `withVariable` jest na poziomie pliku.
  - `[low]` `[reject]` (BH) `metricsOverride` jest ustawiany po wysłaniu `setDeviceMetricsOverride` — odrzucone wywołanie czerwieni test; to strażnik na stan, którego nie pokazałem.
  - `[low]` `[patch]` (BH) Nagłówek harnessu mówił, że `openFixture` zdejmuje wszystko po poprzednim otwarciu — zdanie poprawione.
  - `[low]` `[reject]` (EC) Zapis po timeoucie, jak wyżej — ten sam powód.
  - `[low]` `[reject]` (EC) `metricsOverride` po odrzuconym wywołaniu, jak wyżej — ten sam powód.
  - `[low]` `[reject]` (EC) Zapis przed odpowiedzią `fulfill`, jak wyżej — ten sam powód.
  - `[medium]` `[patch]` (VG) Cofnięcie `runFixtureCase` w `fixtureCase` nie dawało czerwieni — ten sam test z zastępczym `it`.
  - `[low]` `[patch]` (VG) Usunięcie czyszczenia dziennika przed ciałem nie dawało czerwieni — ta sama asercja co wyżej.
  - `[medium]` `[patch]` (IA) Próba ujemna omijała `fixtureCase` — ten sam test z zastępczym `it`.
  - `[low]` `[reject]` (IA) Liczenie pokrycia dalej stoi na deklaracji; ochroną jest czerwony bieg — to czyta ticket („`fixtureCase` daje FAIL”).
  - `[low]` `[reject]` (IA) `reads` i 3 zmienione deklaracje — decyzja `(auto)` w Design Notes.
  - `[low]` `[reject]` (IA) Znaczenie „podany” (nazwa, chwila decyzji, wspólny dziennik) — części rozstrzygnięte w wierszach wyżej; nazwa pliku jest teraz w komentarzu.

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
| `npm run test:edge` (z `__COMPAT_LAYER`, bieg nieważny) | 1 | 9 plików, 106 testów: 24 passed, 82 failed, 866 s; brak linii `EDGE version=` | `4.23-plan-test-2.log` |
| `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; npm run test:edge` (baza ważna) | 1 | 9 plików, 106 testów: 104 passed, 2 failed, 0 skipped, 192 s; `EDGE version=158.0.4370.61` | `4.23-plan-test-4.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) | 0 | 6377 succeeded, 0 failed, 0 skipped | `4.23-plan-test-3.log` |

Środowisko ALDER (fakt od Epic Leada przez Ticket Leada, 2026-12-11): od restartu o 07:30 powłoki agentów mają `__COMPAT_LAYER=DetectorsAppHealth`. Z nią `msedge.exe` uruchamia się ponownie, a proces startu kończy się kodem 0, więc każdy start Edge daje `Edge exited (code 0) before DevToolsActivePort appeared`. To nie jest kod tego ticketu: poprawka w kodzie to ticket 4.25. W 4.23 nie zmieniaj kodu z tego powodu i nie pisz wpisu DW. Pierwszy bieg `test:edge` (`4.23-plan-test-2.log`, 82 failed) miał tę zmienną, więc nie jest bazą.

Czerwone testy w ważnej bazie (`4.23-plan-test-4.log`), oba w `netflix-detail.edge.test.ts`:
- `L3 detail: modal.html > puts the ring on the play button in the modal with no key`
- `L3 detail: modal.html > moves the ring over the actions, down over the content and back up, and keeps it in the modal`

Oba: `the ring is not on a play` (pierścień na `add-to-my-list`), okno `innerWidth 746`, `innerHeight 483`. W 4.22 (rano, przed restartem) te przypadki były zielone (106 passed). Ten ticket ich nie zmienia; plan tego nie bada. Dev zapisuje, czy są czerwone także u niego, i porównuje z tą bazą.

Próba planu D9 (`4.23-plan-probe-d9.log`; tymczasowy plik `web/page/edge/zz-probe-423.edge.test.ts`, usunięty po biegu, bez `__COMPAT_LAYER`): jeden bieg Edge, `[innerWidth, innerHeight, devicePixelRatio]`: `openFixture` → `[746, 483, 1]`; `openShell` → `[1920, 1080, 1]`; `openFixture` → `[1920, 1080, 1]`. D9 jest odtworzony; po poprawce trzeci pomiar ma być `[746, 483, 1]` (równy pierwszemu). Warunek testu D9 „pierwszy pomiar nie jest 1920×1080” na ALDER jest spełniony.

**Commands:**
- `npm ci`, `npm run contracts`, potem `npm run typecheck` (w `web/`) -- expected: kod 0, dwa `tsc`
- `npm test` (w `web/`) -- expected: kod 0, `passed` równe bazie
- `npm run build:shell`, potem `npm run test:edge` (w `web/`) -- w tej samej komendzie najpierw `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue;` (PowerShell) albo `unset __COMPAT_LAYER;` (Bash); expected: 0 skipped, linia `EDGE version=`, `passed` ≥ 107, czerwone tylko 2 przypadki `modal.html` z bazy (109 passed i kod 0, gdy są zielone)
- `dotnet test` i `npm test`: odniesienie 6377 i 2477 passed (baza wyżej)
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) -- expected: kod 0, 0 failed, `succeeded` równe bazie
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23` -- expected: kod 0, `GATE PASS`, `CHECKS … deferred=0`. Bramka trwa ok. 1160 s: uruchom ją w tle i daj jej co najmniej 45 min; najwyżej dwa pełne biegi w całej budowie. `FAIL gate-mutex` albo `gate-logdir` to could-not-run: uruchom później z nowym `-Ref` (np. `4.23-b`), bez wpisu DW.
- `git diff --stat 7b9e4541783504b8d974ad69c2a148cf2bc4c5df` -- expected: tylko pliki z Tasks; bez zmian końców linii w całych plikach

Uwagi do środowiska: na ALDER od 2026-12-11 07:30 usuń `__COMPAT_LAYER` w tej samej komendzie przed `npm run test:edge`, `node --test` i `tools/run-gates.ps1` (PowerShell `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; ...`, Bash `unset __COMPAT_LAYER; ...`); bez tego każdy start Edge jest czerwony. Bez zmiany kodu i bez wpisu DW z tego powodu (ticket 4.25). Świeży worktree potrzebuje `npm ci` i `npm run contracts` przed `typecheck`, `npm test` i `test:edge`, i `npm run build:shell` przed `test:edge`. `tickets.py find` nie działa w nowym worktree: użyj `tools/tickets-sync.py` z folderem epiki.

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna, Edge z oknem, konta Netflix ani żywego checku `tools/check-*`. Headless Edge na fixture'ach w `npm run test:edge` to nie żywy check (AD-18, AD-19).

### Wynik dev (2026-12-11, ALDER)

Logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`. Przed każdym biegiem z Edge w tej samej komendzie `unset __COMPAT_LAYER;` (Bash) albo `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue;` (PowerShell, bramka).

| Komenda (w `web/` dla npm) | Commit | Kod | Wynik | Log |
|---|---|---|---|---|
| `npm run contracts && npm run build:shell` | `a868609a` (kod bazy) | 0 | — | `4.23-dev-baseline-build.log` |
| `npm run test:edge` (baza dev, przed zmianą) | `a868609a` (kod bazy) | 1 | 104 passed, 2 failed, 0 skipped, 178 s | `4.23-dev-test-1.log` |
| `npm run typecheck` | `c689ff81` | 0 | dwa `tsc` | `4.23-dev-typecheck.log` |
| `npm test` | `c689ff81` | 0 | 2477 passed | `4.23-dev-test-2.log` |
| `npm run test:edge` | `c689ff81` | 1 | 107 passed, 2 failed, 0 skipped, 160 s | `4.23-dev-test-3.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` | `c689ff81` | 2 | 6376 succeeded, 1 failed, 0 skipped | `4.23-dev-test-4.log` |
| `npm run typecheck` | `bcb9b49e` | 0 | dwa `tsc` | `4.23-dev-typecheck-2.log` |
| `npm test` | `bcb9b49e` | 0 | 2477 passed | `4.23-dev-test-5.log` |
| `npm run test:edge` | `bcb9b49e` | 1 | 108 passed, 1 failed, 0 skipped, 155 s; `EDGE version=158.0.4370.61` | `4.23-dev-test-6.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23` (jeden bieg) | `bcb9b49e` | 1 | `GATE FAIL` tylko na `npm-test-edge` (108 passed, 1 failed; 165,0 s) | `4.23-dev-test-7-gate.log`, `4.23-gate/` |
| `git diff --stat 7b9e4541 -- . ':(exclude)_bmad-output'` | `bcb9b49e` | 0 | 5 plików z Tasks, końce linii bez zmian (CRLF) | — |

Bramka, pozostałe kroki PASS: `DOTNET passed=6377 failed=0 skipped=0`, `RUNNER vitest passed=2476`, `node passed=115`, `selftest passed=5120`, `check passed=1410 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `MAP covered=18 live-only=252 gap=15`. Liczby poza `vitest-edge` są równe bramce merge'a 4.22 (`4.22-merge-gate.log`); `vitest-edge` to 108 + 1 czerwony = 106 + 3 nowe.

Czerwone testy po biegach:

- `4.23-dev-test-1.log` (baza): `L3 detail: modal.html > puts the ring on the play button in the modal with no key`; `L3 detail: title.html > puts the ring on the play button in the modal of the title with no key`.
- `4.23-dev-test-3.log`: `L3 detail: title.html > puts the ring on the play button in the modal of the title with no key`; `L3 detail: title.html > moves the ring from an action to the next action, down to the content and up to the actions`.
- `4.23-dev-test-6.log`: `L3 detail: modal.html > handles Back on the modal with one click on the close button and no ring, and the page behind it is browse`.
- `4.23-dev-test-7-gate.log` (`4.23-gate/npm-test-edge.log`): `L3 detail: modal.html > moves the ring over the actions, down over the content and back up, and keeps it in the modal`.
- `4.23-dev-test-4.log`: `MediaStation.App.Tests.HttpUpdateTransportTests.A_closed_port_is_a_network_error`: `HttpListenerException` w konstruktorze testu (port zajęty przez inny proces). Ticket nie zmienia kodu .NET; krok `dotnet-test` bramki na `bcb9b49e` jest zielony (6377).

Każdy czerwony przypadek L3 ma tę samą asercję `the ring is not on a play` i te same liczby (pierścień na `add-to-my-list`, `top 571`, okno 746×483). Zestaw czerwonych przypadków zmienia się z biegu na bieg i wychodzi poza 2 przypadki `modal.html` z bazy planu (`title.html`, „handles Back”), więc kryterium 1 nie jest spełnione co do nazw. Te czerwienie są też przed zmianą (`4.23-plan-test-4.log`, `4.23-dev-test-1.log`) i na `master` bez niej (`4.20-merge-gate-2.log`, 09:18). `netflix-detail.edge.test.ts` w tym tickecie ma zmienione tylko 2 deklaracje `fixtureCase`; oba te przypadki są zielone we wszystkich biegach dev. Ticket ich nie naprawia (Ticket Lead, 2026-12-11 09:20).

Czas `npm-test-edge`: 165,0 s w bramce. Przed restartem 97,5 s (`4.22-merge-gate.log`), po restarcie bez tej zmiany 177,2 s (`4.20-merge-gate-2.log`). Trzy nowe przypadki trwają razem ok. 5 s.

Kryteria: 2 i 3 spełnione (3 nowe przypadki zielone w każdym biegu). 1: 0 skipped, `passed` ≥ 107, ale czerwone przypadki nie zawsze są tymi z bazy. 4: `typecheck` i `npm test` spełnione; `dotnet test` 6377 w bramce, 1 czerwony w osobnym biegu. 5: nie spełnione (`GATE FAIL` na jednym przypadku czerwonym w bazie); decyduje Ticket Lead.

- Decyzja Ticket Leada, 2026-12-11 (auto): kryteria 1 i 5 zostają niespełnione co do litery. Czerwone przypadki `netflix-detail` są w bazie, a ich właścicielem jest ticket 4.26. Bramki nie powtarzamy. Niestabilny test .NET: DW-NEW-4.23-1.
- Nowy wynik (2026-12-11, po scaleniu 4.26): kryteria 1 i 5 są spełnione co do litery („Wynik po scaleniu `master`” niżej). Dwa wpisy wyżej opisują stan przed scaleniem.

### Wynik po scaleniu `master` (2026-12-11, ALDER, dev próba 2)

Logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`. Komendy z Edge biegły w tej samej powłoce po `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue`.

| Komenda (w `web/` dla npm) | Commit | Kod | Wynik | Log |
|---|---|---|---|---|
| `git merge-base --is-ancestor 7b9e4541783504b8d974ad69c2a148cf2bc4c5df HEAD` | `b8030517` | 0 | — | — |
| `git merge master` (`c237ae5a`), potem `git commit --no-edit` | `876ec9bf` | 1, potem 0 | 2 konflikty rozwiązane (`## Implementation Notes`) | — |
| `npm run contracts` | `876ec9bf` | 0 | — | `4.23-dev-2-contracts.log` |
| `npm run build:shell` | `876ec9bf` | 0 | — | `4.23-dev-2-build-shell.log` |
| `npm run typecheck` | `876ec9bf` | 0 | dwa `tsc` | `4.23-dev-2-typecheck.log` |
| `npm test` | `876ec9bf` | 0 | 64 pliki, 2477 passed, 0 failed | `4.23-dev-2-test-1.log` |
| `npm run test:edge` | `876ec9bf` | 0 | 9 plików, 110 passed, 0 failed, 0 skipped, 147 s; `EDGE version=158.0.4370.61` | `4.23-dev-2-test-2.log` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.23-m` (jeden bieg) | `876ec9bf` | 0 | `GATE PASS`; `npm-test-edge` 165,8 s | `4.23-dev-2-test-3-gate.log`, `4.23-m-gate/` |
| `git diff --stat c237ae5a HEAD -- . ':(exclude)_bmad-output'` | `876ec9bf` | 0 | 5 plików z Tasks | — |

Czerwonych testów w tych biegach brak.

Bramka: `DOTNET passed=6377 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3778`, `vitest passed=2476`, `vitest-edge passed=110`, `node passed=115`, `selftest passed=5120`, `check passed=1414 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `MAP covered=18 live-only=252 gap=15`. Liczby są równe bramce merge'a 4.20 na `master` (`4.20-merge-gate-3.log`, 11:46), poza `vitest-edge`: 107 tam, 110 tu (3 nowe przypadki D8 i D9). 110 to 106 z bazy, 3 z tego ticketu i 1 z 4.26.

Kryteria: 1 spełnione (kod 0, 110 passed, 0 failed, 0 skipped). 2 i 3 spełnione. 4 spełnione (`typecheck` i `npm test` kod 0, 2477; testy .NET w kroku `dotnet-test` bramki: 6377, 0 failed). 5 spełnione (`GATE PASS`, `deferred=0`; `-Ref` to `4.23-m`).

## Auto Run Result

- Status: `built`. Ran on ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `dancing-tower`, gałąź `ticket/4.23-harness-l3-pokrycie-z-plikow-otwartych`, baza `7b9e4541783504b8d974ad69c2a148cf2bc4c5df` (`git merge-base --is-ancestor` kod 0). Bramka: `GATE FAIL` na jednym przypadku L3 czerwonym już w bazie (niżej).
- Zmiana: D8: harness zapisuje pliki, których dokument podał (`EdgeRun.servedFixtures`, `takeServedFixtures`); `fixtureCase` daje FAIL z nazwą zadeklarowanego pliku, którego harness nie podał (`runFixtureCase`); pliki tylko czytane z dysku są w opcji `reads`. D9: `openFixture` zdejmuje nadpisanie metryk po `openShell`.
- Pliki:
  - `web/page/edge/harness.ts` -- zapis podanych fixture'ów i zdjęcie `setDeviceMetricsOverride` w `openFixture`.
  - `web/page/edge/fixture-cases.ts` -- `runFixtureCase` i opcja `reads`.
  - `web/page/edge/harness.edge.test.ts` -- 3 przypadki D8 i D9; `withVariable` na poziomie pliku.
  - `web/page/edge/netflix-browsing.edge.test.ts`, `netflix-detail.edge.test.ts` -- 3 przypadki z `reads`.
- Review (thorough, 4 soczewki): 22 uwagi (medium 3, low 19). Poprawione 6 wpisów: medium 1 (okablowanie `fixtureCase` bez testu), low 5 (reset dziennika bez testu; komentarz o porównaniu po nazwie; asercja, że Shell nie trafia do zapisu; słaba próba `reads`; zdanie w nagłówku harnessu). Odłożonych 0. Odrzucone (powody w Review Triage Log): zapis po timeoucie przypadku; zapis przy decyzji `fulfill`; czytelnicy `meta` liczą deklaracje; kontrola w jedną stronę; pliki `reads` poza raportami; dublet `servedFixtures`/dziennik; `metricsOverride` po wysłaniu.
- Follow-up review: `false` (poprawiony 1 wpis medium, 0 high).
- Weryfikacja: tabela w `## Verification`, „Wynik dev”. `typecheck` 0; `npm test` 2477 passed; `test:edge` 108 passed, 1 failed; bramka: `GATE FAIL` tylko `npm-test-edge`, `CHECKS … deferred=0`. Żywe pozycje: `not-applicable`, powód `live checks off`.
- Ryzyka i otwarte: (1) przypadki `netflix-detail` „ring not on a play” (okno 746×483) są czerwone po restarcie ALDER, także bez tej zmiany; który przypadek pada, zmienia się z biegu na bieg; blokuje to `GATE PASS` przy merge'u. (2) `HttpUpdateTransportTests.A_closed_port_is_a_network_error` raz padł na zajętym porcie; w bramce zielony. (3) Nowych wpisów DW brak; brak brakującego zapisu AD.
- Nowy wynik, próba 2 (2026-12-11, ALDER): status zostaje `built`. `master` `c237ae5a` scalony do gałęzi (`876ec9bf`). `typecheck` 0; `npm test` 2477 passed; `test:edge` 110 passed, 0 failed, 0 skipped; bramka `-Ref 4.23-m`: `GATE PASS`. Ryzyko (1) wyżej usunął 4.26. Ryzyko (2) ma wpis DW-NEW-4.23-1 (dodał go Ticket Lead po zdaniu (3)). Szczegóły: `## Verification`, „Wynik po scaleniu `master`”. Żywe pozycje: `not-applicable`, powód `live checks off`.
