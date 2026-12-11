---
title: 'Kontrola typów kodu L3 (web/page/edge) i typ Cdp w harnessie'
type: chore
ticket: '22'
created: '2026-12-11'
status: in-progress
baseline_revision: 'b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4'
route: full
route_source: pinned
risk: medium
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

**Problem:** Kod L3 (`web/page/edge/**`, ok. 4600 linii) nie przechodzi kontroli typów: `web/tsconfig.json:20` wyklucza `page/edge` i `page/**/*.edge.test.ts` (decyzja `(auto)` 4.3, plan 4.3 l.165). `tools/cdp.d.mts` ma jednego odbiorcę (`harness.ts`), którego nikt nie sprawdza, a `EdgeRun.cdp` to `any` (`harness.ts:93`). Zmiana nazwy pola albo dryf `cdp.d.mts` przechodzi `npm run typecheck` (retro epic-kontrakt-strony-headless, R3, D4).

**Approach:** Drugi projekt TypeScript `web/tsconfig.edge.json` z typami Node dla `page/edge` i `*.edge.test.ts`; `npm run typecheck` sprawdza oba projekty, więc krok bramki `npm-typecheck` (i `npm-build-shell`) sprawdza też kod L3. `EdgeRun.cdp` i zmienna `cdp` w harnessie dostają typ `Cdp` z `tools/cdp.d.mts`. Błędy, które `tsc` pokaże, dostają najmniejszą poprawkę bez zmiany zachowania.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (sprawdzone 2026-12-11: `ALDER`, `B760 Pro RS/D4`). Live checks off, verification stage off.
- Zachowanie harnessu i testów L3 się nie zmienia. Liczby `passed` po zmianie nie są mniejsze od bazy z 2026-12-11 (commit `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`): `npm test` 2477, `npm run test:edge` 106, `dotnet test MediaStation.slnx --filter "Category!=Desktop"` 6367.
- Poprawki typów w plikach `*.edge.test.ts` są minimalne: usunięcie nieużywanej stałej, typ zamiast `any` tylko tam, gdzie `tsc` tego wymaga. Bez przenoszenia kodu i bez zmiany nazw.
- `@types/node` z wersją dokładną (`--save-exact`, jak inne pakiety w `web/package.json`), linia 24.x (Node `24.22.0` na ALDER, `engines.node >=24.22.0`): `24.19.5`, najnowsza 24.x w rejestrze 2026-12-11.
- Pliki są CRLF (`tsconfig.json`, `package.json`, `harness.ts`, `fixture-cases.ts`, `netflix-watch.edge.test.ts`, `MediaStation.App.csproj`). Edytuj narzędziem PowerShell albo skryptem w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie (AGENTS.md, „Known pitfalls”). Nowy plik `web/tsconfig.edge.json` też CRLF.
- Nowy wpis DW ma placeholder `DW-NEW-4.22-<k>` (k od 1) w nagłówku i w każdym odwołaniu. Tekstów starszych wpisów DW nie zmieniaj.

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts` (poza próbą ujemną, cofniętą), reguł bramki, `tools/run-gates.ps1`, `tools/check-checks-module.ps1` (4.20), `.github/workflows/*.yml`, `tools/cut-release.ps1`, ADR (4.24).
- Wpis DW-410 (budżet bramki, limity).
- Typy Node w głównym `web/tsconfig.json` (kod Shella i strony biegnie w przeglądarce) i przeniesienie do nowego projektu innych plików z `exclude` (`page/runtime/bundle*.test.ts`, `page/drivers/**`): poza zakresem ticketu.
- Zmiana zachowania produktu albo nowy test (próby ujemne są jednorazowe i cofnięte).
- `oversized` w `warnings`. Scalanie gałęzi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Czysty kod | `npm ci`, `npm run contracts`, `npm run typecheck` w `web/` | kod 0; biegną dwa `tsc`: `tsconfig.json`, potem `tsconfig.edge.json` | — |
| Błąd typu w harnessie | w `harness.ts` linia `const typeProbe: number = 'x';` | `npm run typecheck` kod ≠ 0, `error TS2322` w `page/edge/harness.ts` | próba cofnięta, potem kod 0 |
| Dryf `cdp.d.mts` | w `tools/cdp.d.mts` pole `readonly closed` → `readonly closedPromise`, `cdp.mjs` bez zmian | `npm run typecheck` kod ≠ 0, błąd `TS2339`/`TS2551` na `closed` w `page/edge/harness.ts` | próba cofnięta, potem kod 0 |
| Stary `node_modules` | `web/node_modules` bez `@types/node` (checkout sprzed zmiany), `dotnet build src/MediaStation.App -c Debug` | target `BuildWeb` robi `npm ci`, potem `npm run typecheck` przechodzi; build kod 0 | bez poprawki warunku: `TS2688 Cannot find type definition file for 'node'`, build czerwony |
| Podmiana metody w teście | `netflix-errors.edge.test.ts:238` przypisuje `current.cdp.send = ...` na typie `Cdp` | `tsc` bez błędu, `npm run test:edge` 106 passed | — |

</intent-contract>

## Code Map

- `web/tsconfig.json` -- główny projekt: `types: ["vite/client"]`, `include` `shell/src`, `page`, `contracts/...`, `exclude` z `page/edge` i `page/**/*.edge.test.ts` (l.20). Nie zmieniaj: wykluczenie zostaje, bo te pliki należą teraz do drugiego projektu.
- `web/package.json` -- `typecheck` = `tsc -p tsconfig.json` (l.14); `build:shell` = `npm run typecheck && vite build shell` (l.17), więc bramka sprawdza typy w krokach `npm-build-shell` i `npm-typecheck` (`tools/run-gates.ps1:191`, `Args = 'run typecheck'`; pliku bramki nie zmieniasz). `devDependencies` z wersjami dokładnymi; `@types/node` nie ma w `package-lock.json`.
- `web/page/edge/harness.ts` -- l.5 komentarz „outside `tsc` … no `@types/node`”; l.26 `import { Cdp, selectPageTarget } from '../../../tools/cdp.mjs'` (TS z `moduleResolution: bundler` czyta `tools/cdp.d.mts`); l.93 `cdp: any` w `EdgeRun`; l.331 `let cdp: any = null`; l.333 `let exitInfo: { code; signal; error? } | null`, przypisywane tylko w callbackach `child.once` (l.338-345); l.394 `if (cdp !== null) cdp.close()` w sprzątaniu; l.435-438 i l.461-464 `exitInfo as NonNullable<typeof exitInfo>` (dziś typ `never`: TS2339 na `code` i `error`); l.484 `cdp = await Cdp.open(...)`; użycia `cdp.` w handlerach i funkcjach do l.742; l.752 obiekt biegu `{ cdp, ... }`.
- `web/page/edge/fixture-cases.ts:27` -- `it(title, { meta: { fixtures: [...files] } }, ...)`: TS2769, bo `TaskMeta` Vitesta nie zna `fixtures`. Pole czytają `tools/l3-fixture-cases.mjs` i `collect-fixture-cases.mjs` (nie zmieniaj ich).
- `web/page/edge/netflix-watch.edge.test.ts:51`, `:55` -- `EPISODE_ROOT`, `VOLUME_ROOT` nieużywane (TS6133; plan 4.15, Open (3)).
- `web/page/edge/netflix-errors.edge.test.ts:225-238` -- `current.cdp.on(...)` i podmiana `current.cdp.send` na jednym obiekcie; przechodzi `tsc` z typem `Cdp` (próba planu).
- `tools/cdp.d.mts` -- typy klienta: `class Cdp` (l.52-64: `open`, `mode`, `closed`, `violation`, `on`, `send`, `evaluate`, `close`), `selectPageTarget` (l.17). Bez DOM i bez `@types/node` (komentarz l.1-2 zostaje prawdziwy). Nie zmieniaj.
- Komentarze „outside `tsc`” w nagłówkach: `harness.ts:5`, `fixture-cases.ts:1`, `fixture-coverage.edge.test.ts:1`, `harness.edge.test.ts:1`, `netflix-browsing.edge.test.ts:2`, `netflix-cases.ts:4`, `netflix-detail.edge.test.ts:2`, `netflix-errors.edge.test.ts:3`, `netflix-playback.edge.test.ts:5`, `netflix-watch.edge.test.ts:3`, `netflix.edge.test.ts:2`, `page-steps.ts:2`, `shell-long-title.edge.test.ts:15`. Po zmianie są nieprawdziwe. Komentarze innych plików z `exclude` (`page/runtime/*`, `page/drivers/**`) zostają.
- `src/MediaStation.App/MediaStation.App.csproj:93-94` -- target `BuildWeb` (każdy build App, także `dotnet test` i krok `dotnet-test` bramki, który biegnie przed `npm-ci`): `npm ci` tylko gdy brak `node_modules` albo `node_modules\esbuild\package.json` (wzór z story 6.6), potem `npm run typecheck` w Debug (l.98). Checkout ze starym `node_modules` nie ma `@types/node`, więc bez nowego warunku build App jest czerwony. `ConfigurationPlaceGuardTests` liczy miejsca konfiguracji w `.csproj` (warunki z `Configuration` i pochodnymi); warunek z `Exists(...)` nie jest takim miejscem: test musi zostać zielony.
- `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:12` -- lista kroków bramki; bez zmian.
- Baza `vitest-edge`: 9 plików, 106 testów, `EDGE version=158.0.4370.61`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/package.json`, `web/package-lock.json` -- w `web/`: `npm install --save-dev --save-exact @types/node@24.19.5`; skrypt `typecheck` = `tsc -p tsconfig.json && tsc -p tsconfig.edge.json`; sprawdź `git diff` (CRLF, tylko nowe linie) -- typy Node dla L3, jeden skrypt dla bramki i dla buildu App
- [ ] `web/tsconfig.edge.json` (nowy) -- `extends: "./tsconfig.json"`, `compilerOptions.types: ["node"]`, `include: ["page/edge", "page/**/*.edge.test.ts"]`, `exclude: []` -- osobny projekt L3; typy Node nie wchodzą do kodu przeglądarki
- [ ] `src/MediaStation.App/MediaStation.App.csproj` -- warunek `npm ci` (l.94) dostaje `or !Exists('$(MediaStationWebDir)node_modules\@types\node\package.json')`; komentarz l.93 jednym zdaniem mówi też o `@types/node` (ticket 4.22) -- build App ze starym `node_modules` robi `npm ci`, zanim `typecheck` sprawdzi L3
- [ ] `web/page/edge/harness.ts` -- `EdgeRun.cdp: Cdp` (l.93); `let cdp: Cdp | null = null` (l.331, dla sprzątania); w l.484 `const client = await Cdp.open(...)`, potem `cdp = client`, a handlery, funkcje biegu i obiekt biegu (l.752, `cdp: client`) używają `client`; nazwany typ `ExitInfo` (l.333) i odczyt w pętlach l.435-438 i l.461-464 bez typu `never` (np. funkcja `exitState(): ExitInfo | null`); komentarz l.5: plik sprawdza `tsc -p tsconfig.edge.json` (`npm run typecheck`) -- typ `Cdp` zamiast `any`, `cdp.d.mts` sprawdzany przez harness
- [ ] `web/page/edge/fixture-cases.ts` -- rozszerzenie modułu `declare module 'vitest' { interface TaskMeta { fixtures?: string[] } }` z komentarzem (pole czyta `l3-fixture-cases.mjs`); nagłówek l.1 -- TS2769 bez zmiany zachowania
- [ ] `web/page/edge/netflix-watch.edge.test.ts` -- usuń `EPISODE_ROOT` (l.51) i `VOLUME_ROOT` (l.55); nagłówek l.3 -- TS6133
- [ ] `web/page/edge/{fixture-coverage,harness,netflix-browsing,netflix-detail,netflix-errors,netflix-playback,netflix}.edge.test.ts`, `shell-long-title.edge.test.ts`, `netflix-cases.ts`, `page-steps.ts` -- w nagłówku tylko fraza „outside `tsc` (see harness.ts)” → „checked by `tsc -p tsconfig.edge.json` (see harness.ts)” (albo równoważna); reszta zdania bez zmian -- komentarze zgodne z kodem
- [ ] pliki z błędami, które `npm run typecheck` pokaże po zadaniach wyżej (próba planu: tylko te 7 błędów) -- najmniejsza poprawka bez zmiany zachowania, każda w `## Implementation Notes` -- zielony `typecheck`
- [ ] próby ujemne (Verify 1) -- dwie próby z I/O Matrix (błąd typu w `harness.ts`, dryf pola `closed` w `cdp.d.mts`), każda: zmiana, `npm run typecheck` (kod i linia błędu w planie), cofnięcie (`git diff --stat` czysty dla tego pliku), `npm run typecheck` kod 0
- [ ] próba starego `node_modules` -- `Remove-Item -Recurse web/node_modules/@types/node`, `dotnet build src/MediaStation.App -c Debug` (log), oczekiwane: `npm ci` w logu, kod 0, `web/node_modules/@types/node/package.json` istnieje
- [ ] ten plan -- komendy, kody wyjścia, commit i liczby `passed` w `## Verification`; logi pełnych biegów w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/4.22-dev-test-<k>.log` z nazwami czerwonych testów

**Acceptance Criteria:**
- Given drzewo po zmianie i `npm ci`, `npm run contracts`, when biegnie `npm run typecheck` w `web/`, then kod 0, a log pokazuje dwa wywołania `tsc` (`tsconfig.json`, `tsconfig.edge.json`).
- Given `web/page/edge/**`, when szukasz `cdp: any` (`git grep -n "cdp: any" -- web/page/edge`), then brak trafień, a `EdgeRun.cdp` ma typ `Cdp`.
- Given `npm test` i `npm run test:edge` (po `npm run build:shell`), when porównujesz z bazą, then `npm test` 2477 passed, `test:edge` 106 passed (nie mniej), 0 failed.
- Given `dotnet test MediaStation.slnx --filter "Category!=Desktop"`, when biegnie po zmianie, then 0 failed (w tym `ConfigurationPlaceGuardTests`, `RunGatesScriptTests`), 6367 succeeded jak w bazie.
- Given gałąź z całą zmianą na ALDER, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.22`, then `GATE PASS` (w tym `PASS npm-build-shell`, `PASS npm-typecheck`, `PASS npm-test-edge`), a czas kroków `npm-build-shell` i `npm-typecheck` jest w planie.

## Implementation Notes

Dev 4.22, 2026-12-11, ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `constant-aspen`, baza `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` (`git merge-base --is-ancestor` kod 0).

- `web/package.json`, `web/package-lock.json`: `@types/node` `24.19.5` (`--save-exact`), skrypt `typecheck` = `tsc -p tsconfig.json && tsc -p tsconfig.edge.json`. Lockfile: tylko wpis `@types/node` i jego zależność `undici-types` (18 nowych linii).
- `web/tsconfig.edge.json` (nowy, CRLF): `extends ./tsconfig.json`, `types: ["node"]`, `include: ["page/edge", "page/**/*.edge.test.ts"]`, `exclude: []`.
- `src/MediaStation.App/MediaStation.App.csproj`: warunek `npm ci` dostał trzeci człon `!Exists(...node_modules\@types\node\package.json)`; komentarz (po polsku, jak reszta tego komentarza) mówi o tickecie 4.22. Test `ConfigurationPlaceGuardTests` zielony (w pełnym `dotnet test`).
- `web/page/edge/harness.ts`: `EdgeRun.cdp: Cdp`; `let cdp: Cdp | null` tylko dla sprzątania; `const client = await Cdp.open(...)`, `cdp = client`, handlery i funkcje biegu używają `client`; obiekt biegu `cdp: client`. Nazwany `interface ExitInfo`; `exitState()` zwraca `ExitInfo | null`, dwie pętle czytają `const info = exitState()` zamiast `exitInfo as NonNullable<typeof exitInfo>` (typ `never`). Komentarz nagłówka (l.5) zaktualizowany. Zachowanie bez zmian: te same wywołania w tej samej kolejności.
- `web/page/edge/fixture-cases.ts`: `declare module 'vitest' { interface TaskMeta { fixtures?: string[] } }` z komentarzem; nagłówek.
- `web/page/edge/netflix-watch.edge.test.ts`: usunięte `EPISODE_ROOT` i `VOLUME_ROOT` (nieużywane, TS6133).
- Nagłówki 11 plików `page/edge`: fraza „outside `tsc`” → „checked by `tsc -p tsconfig.edge.json`”.
- Pierwszy `npm run typecheck` po zadaniach infrastrukturalnych pokazał dokładnie te 7 błędów, które przewidziała próba planu (fixture-cases.ts:27 ×1, harness.ts:437/463 ×4, netflix-watch.edge.test.ts:51/55 ×2). Po poprawkach kod 0.
- Uwaga: plik `netflix-errors.edge.test.ts` ma w bazie (HEAD) jeden znak sterujący w treści; nie moja zmiana, nie ruszony.
- Uwaga: w PowerShell `R` jest aliasem `Invoke-History`; pomocnik edycji nazwany `Swap-Text`. Pierwszy skrypt zamiany w `fixture-cases.ts` zepsuł komentarz sekwencjami `` `f ``/`` `t ``; poprawione przed commitem, `git diff` sprawdzony.

## Plan Change Log

## Review Triage Log

## Design Notes

- Decision (2026-12-11 (auto), Plan 4.22): zmiana decyzji `(auto)` 4.3 z 2026-12-06 „harness i pliki `*.edge.test.ts` są poza `tsc`” (plan 4.3, l.165). Od tego ticketu kod L3 jest w `tsc`, w osobnym projekcie `web/tsconfig.edge.json` z `@types/node`. Powód: retro epic-kontrakt-strony-headless, R3, D4: bez kontroli typów zmiana nazwy pola albo dryf `tools/cdp.d.mts` przechodzi `npm run typecheck`. Koszt: jedna zależność deweloperska (`@types/node`, wersja dokładna) i ok. 2 s `tsc` na ALDER (próba planu), dwa razy w bramce (`npm-build-shell` i `npm-typecheck`).
- Dlaczego osobny projekt: typy Node w głównym `tsconfig.json` pozwoliłyby na `process` czy `node:fs` w kodzie Shella i strony, który biegnie w przeglądarce. `extends` daje te same opcje ścisłości (`strict`, `noUncheckedIndexedAccess`, `noUnused*`), `types: ["node"]` zastępuje `vite/client` (kod L3 nie używa `import.meta.env`).
- Próba planu (2026-12-11, ALDER, `npm install --no-save @types/node@24.19.5`, tymczasowy projekt jak wyżej, cofnięte): 7 błędów: `fixture-cases.ts:27` TS2769 (`meta.fixtures`), `harness.ts:437`, `:463` TS2339 ×4 (`exitInfo` jako `never`), `netflix-watch.edge.test.ts:51`, `:55` TS6133. Z `EdgeRun.cdp: Cdp` — te same 7. Z `let cdp: Cdp | null` — dodatkowo 17× TS18047 („possibly null”) w handlerach i funkcjach po l.484; stąd `const client` po `Cdp.open`. Z rozszerzeniem `declare module 'vitest' { interface TaskMeta { fixtures?: string[] } }` w `fixture-cases.ts` błąd TS2769 znika (Vitest 5 eksportuje `TaskMeta` z `vitest`). Logi: `%TEMP%\mediastation-briefs\4.22-plan-probe-tsc.log`, `-2.log`, `-3.log`, `-4.log`.
- Granica sprawdzenia dryfu: `tsc` sprawdza kod L3 wobec `cdp.d.mts`. Zmiana nazwy w `cdp.d.mts` daje czerwień (próba ujemna). Zmiana tylko w `cdp.mjs`, bez `cdp.d.mts`, nie jest błędem typu; łapią ją testy L4 (`tools/cdp.test.mjs`) i L3 w biegu.
- Warunek `npm ci` w `.csproj`: target `BuildWeb` App biegnie w każdym buildzie (także w kroku `dotnet-test` bramki przed `npm-ci` i w Debug każdego checkoutu); `npm run typecheck` z drugim projektem potrzebuje `@types/node`. Wzór: warunek `esbuild` (story 6.6).

## Verification

Baza (2026-12-11, ALDER, commit `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4`, przed zmianą; logi w `C:/Users/fpiec/AppData/Local/Temp/mediastation-briefs/`):

| Komenda (w `web/` dla npm) | Kod | Wynik | Log |
|---|---|---|---|
| `npm ci` | 0 | — | `4.22-plan-npm-ci.log` |
| `npm run contracts` | 0 | — | `4.22-plan-contracts.log` |
| `npm run typecheck` | 0 | jeden `tsc`, ok. 3 s | `4.22-plan-typecheck.log` |
| `npm test` | 0 | 64 pliki, 2477 passed | `4.22-plan-test-1.log` |
| `npm run build:shell` | 0 | — | `4.22-plan-build-shell.log` |
| `npm run test:edge` | 0 | 9 plików, 106 passed, `EDGE version=158.0.4370.61`, 98 s | `4.22-plan-test-2.log` |
| `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) | 0 | 6367 succeeded, 0 failed, 0 skipped (Core 2 min 17 s, App 5 s) | `4.22-plan-test-3.log` |

Czerwone testy w bazie: brak (we wszystkich trzech pełnych biegach: `4.22-plan-test-1.log`, `-2.log`, `-3.log`).

**Commands:**
- `npm ci` (w `web/`, po zmianie lockfile), `npm run contracts`, potem `npm run typecheck` -- expected: kod 0, dwa `tsc`
- dwie próby ujemne z I/O Matrix, każda z `npm run typecheck` -- expected: kod ≠ 0 z błędem w `page/edge/harness.ts`; po cofnięciu kod 0
- `git grep -n "cdp: any" -- web/page/edge` -- expected: brak trafień (kod 1)
- `npm test` (w `web/`) -- expected: kod 0, 2477 passed
- `npm run build:shell`, potem `npm run test:edge` (w `web/`) -- expected: kod 0, 106 passed, linia `EDGE version=`
- `Remove-Item -Recurse web/node_modules/@types/node`, potem `dotnet build src/MediaStation.App -c Debug` -- expected: `npm ci` w logu, kod 0
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) -- expected: kod 0, 0 failed, `succeeded` równe bazie
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.22` -- expected: kod 0, `GATE PASS`, `CHECKS … deferred=0`. Bramka trwa ok. 1155 s (pomiar końcowy epiki); uruchom ją w tle i zaplanuj na nią co najmniej 45 min. Najwyżej dwa pełne biegi w całej budowie. `FAIL gate-mutex` (trzy bramki czekają na jeden mutex) to could-not-run, nie czerwień: uruchom później z nowym `-Ref` (np. `4.22-b`), bez wpisu DW.
- `git diff --stat` -- expected: tylko pliki z Tasks; bez zmian końców linii w całych plikach

Uwagi do środowiska: świeży worktree potrzebuje `npm ci`, `npm run contracts` przed `typecheck`, `npm test`, `test:edge`, i `npm run build:shell` przed `test:edge`. `tickets.py find` wymaga `_bmad/custom/config.user.toml` (git-ignored); w tym worktree `find` działa.

Live (not-applicable: live checks off, verification stage off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna, Edge z oknem, konta Netflix ani żywego checku `tools/check-*`. Headless Edge na fixture'ach w `npm run test:edge` to nie żywy check (AD-18, AD-19).

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `4.22 full. Halt after planning.`). Ran on ALDER (`ALDER`, `B760 Pro RS/D4`), worktree `constant-aspen`, gałąź `ticket/4.22-kontrola-typow-kodu-l3-web-page-edge`, baza `b8f12691b5aae5af1683a8bdf4c6a1e90935c3c4` (`git merge-base --is-ancestor` kod 0).
- Route `full` (pinned), risk `medium` (z ticketu; badanie go nie podnosi: zmiana typów bez zmiany zachowania, a jedyna zmiana poza `web/` to warunek `npm ci` w `.csproj`, sprawdzany przez `dotnet test` i bramkę).
- Zmiana decyzji `(auto)` 4.3 „`edge/` poza `tsc`” zapisana w Design Notes z datą 2026-12-11 `(auto)`. Wpis do Notes epiki należy do Epic Leada (plan nie pisze w plikach ticketów).
- Próba planu: 7 błędów `tsc` w 3 plikach; poprawki w Tasks. Baza testów w `## Verification` (2477 / 106 / 6367, 0 czerwonych).
- `followup_review_recommended: false` (ustawia go tylko step-04). Nowych wpisów DW brak.
- Uwaga dla dev: `web/node_modules` w tym worktree ma `@types/node@24.19.5` z próby (`npm install --no-save`); `npm install --save-dev --save-exact` z Tasks i tak zapisze pakiet w `package.json` i lockfile.
