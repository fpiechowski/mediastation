---
title: 'Sondy Node używają wspólnej reguły celu strony selectPageTarget (DW-468, część sond)'
type: refactor
ticket: '3'
created: '2026-12-22'
status: in-review
baseline_revision: afd322334ee67535765cedd322e5bcaf0792eb3a
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R6

**Problem:** Dwie sondy Node wybierają cel strony starym filtrem DW-409 (`type === 'page'` i bez `devtools://`): `startSession` w `tools/netflix-probe-common.mjs` i `pageTarget()` w `tools/netflix-dump-screens.mjs`. Na Edge 158 ten filtr bierze `edge://sync-confirmation-dialog/` zamiast `about:blank` (DW-409), a `tools/cdp.mjs` nazywa `selectPageTarget` jedyną regułą narzędzi (AD-19, DW-468).

**Approach:** `netflix-probe-common.mjs` dostaje jedną wspólną funkcję czekania na cel strony, która pyta `/json/list` i wybiera cel przez `selectPageTarget` z `cdp.mjs`. Oba miejsca sond używają tej funkcji. Test Node czyta tabelę `tools/fixtures/cdp-targets.json` (trzeci czytelnik tej samej tabeli) i sprawdza, że żadne z dwóch miejsc nie ma własnego filtru.

## Boundaries & Constraints

**Always:**
- Wybór celu w sondach to dokładnie `selectPageTarget` z `tools/cdp.mjs`: dla każdego wiersza tabeli z `expect` wynik to ten sam obiekt, który wybiera `selectPageTarget`; dla wiersza z `error` brak celu daje błąd, którego komunikat zawiera tekst `error` wiersza.
- Test czyta tabelę `tools/fixtures/cdp-targets.json` z dysku, nie własną kopię przypadków.
- Zachowanie pętli czekania zostaje: odpytywanie co 500 ms, najwyżej 120 prób, brak odpowiedzi Edge albo lista bez celu strony to kolejna próba, nie błąd.
- `startSession`: błąd startu Edge (`spawnError`) przerywa czekanie i ma pierwszeństwo przed błędem `no page target` (jak dziś).
- Komunikat błędu braku celu zaczyna się od `no page target` (jak dziś) i nie zawiera adresu strony.
- Klient CDP sond zostaje w trybie `account-manual`; reszta `startSession` i przebiegu `netflix-dump-screens.mjs` bez zmiany.

**Never:**
- Nie zmieniać `tools/cdp.mjs` (ani `selectPageTarget`, ani komentarzy) i nie zmieniać `tools/fixtures/cdp-targets.json` (także pola `comment`; ticket 4.21).
- Nie zmieniać pięciu `tools/check-browserhost-*.ps1` ani `Start-CheckBrowser` / `Select-CdpPageTarget` w `tools/MediaStation.Checks.psm1` (migracja DW-404, epika 6, wpis 6.9).
- Nie zmieniać `tools/osk-overlay-probe/run.mjs` (ma własnego klienta CDP, DW-213, DW-225; poza zakresem DW-468), tylko zapisać to w linii Update DW-468.
- Nie przenosić sond na `openServiceProfile` i nie pisać przechwytywania sondy dryfu (wpis 7.5).
- Nie uruchamiać sond na koncie, Edge z oknem ani żywych checków; nie dodawać `--manual` w żadnym poleceniu agenta.
- Nie zamykać DW-468: zostaje `open`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6-a | Wiersz tabeli z `expect` | `fetchList` zwraca `targets` wiersza (np. `sync-dialog-and-blank`, `blank-first-then-a-site`, `no-blank-skips-devtools-and-edge`) | funkcja zwraca ten sam obiekt co `selectPageTarget(targets)` (cel o `id` = `expect`) | brak błędu |
| R6-b | Wiersz tabeli z `error` | `fetchList` zwraca `targets` wiersza (`[]`, `null`, same inne typy, same `edge://` i `devtools://`, same `null`) przy każdej próbie | po ostatniej próbie błąd; komunikat zaczyna się od `no page target` i zawiera tekst `error` wiersza | błąd po wyczerpaniu prób |
| R6-c | Edge jeszcze nie odpowiada | pierwsza próba: `fetchList` rzuca; druga: `[]`; trzecia: lista z `about:blank` | funkcja zwraca cel `about:blank` po trzeciej próbie | błędy prób 1 i 2 nie wychodzą na zewnątrz |
| R6-d | Przerwanie z zewnątrz | `stopped()` daje `true` przed próbą | funkcja zwraca `null` bez kolejnego wywołania `fetchList` | brak błędu; wołający sprawdza `spawnError` |
| R6-e | Stary filtr wraca w jednym miejscu | `type === 'page'` w `startSession` albo w `netflix-dump-screens.mjs`, albo stary filtr w ciele wspólnej funkcji | test tego miejsca jest czerwony | — |

</intent-contract>

## Code Map

- `tools/cdp.mjs` -- tylko do odczytu. `selectPageTarget` (l. 64-72): reguła DW-409; rzuca `no page target among <n> targets (<m> of type page)` albo `must be an array`. Wzór pętli czekania z `selectPageTarget` i komunikatem `no page target in ... ms: <powód>`: `openServiceProfile`, l. 446-462.
- `tools/netflix-probe-common.mjs` -- `startSession` (l. 267-289): pętla l. 278-283 ze starym filtrem w l. 282 (`list?.find((entry) => entry.type === 'page' && !entry.url.startsWith('devtools://'))`), potem `spawnError` (l. 284) i `no page target` (l. 285). Import z `./cdp.mjs` w l. 12 (dziś tylko `Cdp`). `sleep` w l. 22. Moduł nie ma efektów ubocznych przy imporcie (test go importuje).
- `tools/netflix-dump-screens.mjs` -- `pageTarget()` (l. 62-65) ze starym filtrem w l. 64; pętla w l. 214-219 (`pageTarget().catch(() => null)`, 120 prób po 500 ms, potem `no page target`). Import z `./netflix-probe-common.mjs` w l. 21. Skrypt ma kod na najwyższym poziomie (odmowa `not-under-runner`, start Edge), więc test go nie importuje; uruchamia go tylko jako proces potomny (test l. 552-565 zostaje).
- `tools/netflix-probe-common.test.mjs` -- testy L4 sond (`node --test`, krok `selftests` bramki). Wzór tabeli z dysku: `LOCK_TABLE` / `readLockCases` / `lockCases` (l. 375-384) i test `the shape`. Import z `./netflix-probe-common.mjs` w l. 11.
- `tools/cdp.test.mjs` -- tylko do odczytu; wzór testu tabeli `cdp-targets.json` (l. 557-591).
- `tools/fixtures/cdp-targets.json` -- tylko do odczytu; 17 wierszy (12 `expect`, 5 `error`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `### DW-468` (l. 5020-5027): `owner: epic-nocna-sonda-dryfu (sondy); checki z migracją DW-404`, `status: open`.
- Inne miejsca z `type === 'page'` w `tools/*.mjs` (sprawdzone 2026-12-22): `cdp.mjs:68` (reguła), `probe-slow-netflix.mjs:202` (typ celu z `Target.attachedToTarget`, gniazdo przeglądarki przez `/json/version`, bez wyboru celu strony), `probe-slow-netflix.test.mjs:273` (wpis logu). Poza `tools/*.mjs`: `tools/osk-overlay-probe/run.mjs:323` (stary filtr, własny klient).

## Tasks & Acceptance

**Execution:**
- [x] `tools/netflix-probe-common.mjs` -- dodać eksport `waitForPageTarget(port, { tries = 120, stepMs = 500, fetchList, stopped = () => false } = {})`: przed każdą próbą sprawdza `stopped()` (wtedy zwraca `null`), czeka `stepMs`, woła `fetchList(\`http://127.0.0.1:${port}/json/list\`)` (domyślnie `fetch(url).then((reply) => reply.json())`) i zwraca `selectPageTarget(list)`; błąd pobrania albo wyboru to kolejna próba; po ostatniej próbie rzuca `Error(\`no page target after ${tries} tries: ${ostatni powód}\`)`. Zaimportować `selectPageTarget` z `./cdp.mjs`. W `startSession` zastąpić pętlę l. 278-283 wywołaniem z `stopped: () => Boolean(session.spawnError)`; `spawnError` ma pierwszeństwo także wtedy, gdy funkcja rzuci. Komentarz funkcji: reguła `selectPageTarget` (DW-409, DW-468), test na tabeli `fixtures/cdp-targets.json` -- AD-19, DW-468.
- [x] `tools/netflix-dump-screens.mjs` -- usunąć `pageTarget()` (l. 62-65); pętlę l. 214-219 zastąpić `const target = await waitForPageTarget(CDP_PORT);` z importem z `./netflix-probe-common.mjs`. Błąd braku celu idzie do istniejącego `catch` (wynik `error`, kod 1, jak dziś) -- DW-468.
- [x] `tools/netflix-probe-common.test.mjs` -- nowa sekcja „7.3 (DW-468): the page target of the probes on the table `fixtures/cdp-targets.json`”: (a) test, że tabela jest czytelna i ma wiersze `expect` i `error` (tabela czytana w teście, jak `readLockCases`, więc brak pliku daje czerwień, nie zero testów); (b) jeden test na wiersz: R6-a (`assert.equal` z `selectPageTarget(row.targets)` i z celem o `id` = `expect`), R6-b (`assert.rejects`, komunikat zaczyna się od `no page target` i zawiera `row.error`), `tries` 2-3, `stepMs: 0`; (c) R6-c i R6-d; (d) dla każdego z dwóch plików sond (`netflix-probe-common.mjs`, `netflix-dump-screens.mjs`) osobny test na tekście źródła: plik woła `waitForPageTarget(` i nie ma wzorca `/\.type\s*===?\s*['"]page['"]/` -- verify (1), (2), I/O R6-a…R6-e.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- w `DW-468`: `owner:` zmienić na `checki z migracją DW-404`; `status: open` zostaje; dodać linię `Update 2026-12-22 (auto), ticket 7.3 (epic-nocna-sonda-dryfu), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` (nazwa maszyny z identyfikacji etapu dev, gdy to inna maszyna) z wynikiem: dwa miejsca sond zmigrowane na `selectPageTarget` przez `waitForPageTarget`, test L4 na tabeli, SHA commitu kodu; zostają pięć `check-browserhost-*.ps1` i `Start-CheckBrowser` (migracja DW-404, epika 6, 6.9); `tools/osk-overlay-probe/run.mjs:323` ma ten sam stary filtr, ale własnego klienta (DW-213, DW-225) -- verify (4).
- [x] Przypadek ujemny (verify (2)), po commicie kodu, każdy osobno i z powrotem przez `git checkout -- <plik>`: (i) w `startSession` przywrócić starą pętlę z `entry.type === 'page'`; (ii) w `netflix-dump-screens.mjs` przywrócić `pageTarget()` ze starym filtrem; (iii) w ciele `waitForPageTarget` zamienić `selectPageTarget(list)` na stary filtr. Po każdym: `node --test tools/netflix-probe-common.test.mjs`, zapisać czerwone testy (oczekiwane: (i) test źródła `netflix-probe-common.mjs`; (ii) test źródła `netflix-dump-screens.mjs`; (iii) wiersze tabeli co najmniej `sync-dialog-and-blank`, `blank-wins-over-a-site`, `refuses-only-edge-and-devtools-pages` i test źródła `netflix-probe-common.mjs`). Wynik i `git status` (czysto) zapisać w `## Implementation Notes`.

**Acceptance Criteria:**
- R6: WHEN `node --test tools/netflix-probe-common.test.mjs` biegnie, the system shall wykonać co najmniej jeden test na każdy wiersz `tools/fixtures/cdp-targets.json` i dać kod wyjścia 0.
- R6: WHEN plik `tools/fixtures/cdp-targets.json` nie istnieje albo nie jest JSON, the system shall dać czerwony test tabeli w `tools/netflix-probe-common.test.mjs`.
- R6: WHEN stary filtr `type === 'page'` wraca w `startSession`, w `netflix-dump-screens.mjs` albo w `waitForPageTarget`, the system shall dać czerwony test tego miejsca.
- R6: WHEN `Select-String -Path tools/*.mjs -Exclude *.test.mjs -Pattern "\.type === 'page'"` biegnie, the system shall znaleźć tylko `cdp.mjs`.
- R6: WHEN gałąź jest gotowa, the system shall mieć pusty `git diff afd322334ee67535765cedd322e5bcaf0792eb3a -- tools/cdp.mjs tools/fixtures/cdp-targets.json tools/MediaStation.Checks.psm1 tools/check-browserhost-*.ps1`.
- R6: WHEN `netflix-dump-screens.mjs` biegnie bez `MS_FOREGROUND_LOCK_OWNER` i bez `--manual`, the system shall odmówić z kodem 2 i powodem `not-under-runner` (istniejący test zostaje zielony).
- R6: WHEN wpis 7.3 jest zbudowany, the system shall mieć w `DW-468` status `open`, właściciela `checki z migracją DW-404` i linię Update z wynikiem.
- R6: WHEN bramka biegnie na gałęzi, the system shall dać `GATE PASS` i linię `MAP ... gap=<n>` bez wzrostu `gap` względem `master`.

## Implementation Notes

Dev 7.3 (`bmad-build-auto`, trasa `full`, Dev in place), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Base `afd322334ee67535765cedd322e5bcaf0792eb3a` (`git merge-base --is-ancestor` exit 0).

- Pliki: `tools/netflix-probe-common.mjs` (nowy eksport `waitForPageTarget`, import `selectPageTarget`, `startSession` woła funkcję ze `stopped: () => Boolean(session.spawnError)`; `spawnError` ma pierwszeństwo, także gdy funkcja rzuci), `tools/netflix-dump-screens.mjs` (usunięte `pageTarget()`, pętla zastąpiona `waitForPageTarget(CDP_PORT)`), `tools/netflix-probe-common.test.mjs` (sekcja 7.3: test tabeli, 17 testów wierszy, R6-c, R6-d, test „bez adresu w błędzie”, dwa testy źródła), `deferred-work.md` (DW-468: `owner: checki z migracją DW-404`, `status: open`, linia Update 2026-12-22).
- Commity: kod `7eaadb82392665873e011a96c61aa57cc2a632f6`, DW-468 `f3672644d42a3b8e9d6b60d87e3848a474f9533f`.
- Decyzja (auto): komunikat błędu to `no page target after <n> tries: <komunikat selectPageTarget>`; komunikat `selectPageTarget` nie niesie adresu strony, więc spełnia „bez adresu”. Test sprawdza to osobno.
- Przypadek ujemny (po commicie kodu, każdy osobno, potem `git checkout -- <plik>`; skrypt `%TEMP%\mediastation-briefs\7.3-negative.mjs`): (i) stary filtr w `startSession`: kod 1, czerwony tylko test źródła `netflix-probe-common.mjs`; (ii) stary filtr w `netflix-dump-screens.mjs`: kod 1, czerwony tylko test źródła `netflix-dump-screens.mjs`; (iii) stary filtr w ciele `waitForPageTarget`: kod 1, czerwone 13 wierszy tabeli (m.in. `sync-dialog-and-blank`, `blank-wins-over-a-site`, `refuses-only-edge-and-devtools-pages`), test „bez adresu” i test źródła `netflix-probe-common.mjs`. Po każdym `git status --short -- tools` puste.
- `tools/osk-overlay-probe/run.mjs:323` bez zmiany; zapisane w linii Update DW-468.

## Plan Change Log

## Review Triage Log

## Design Notes

- Jedna wspólna funkcja zamiast dwóch kopii pętli (decyzja 2026-12-22 (auto), Plan 7.3). Obie pętle są dziś kopiami (120 prób, 500 ms, `/json/list`). Funkcja w `netflix-probe-common.mjs` daje jedno miejsce do testu na tabeli; `netflix-dump-screens.mjs` już importuje z tego modułu. Nie przenosić całego startu Edge z `netflix-dump-screens.mjs` do `startSession`: to większa zmiana i wpis 7.5 buduje nowe narzędzie na `openServiceProfile`.
- Test źródła dla dwóch miejsc (decyzja 2026-12-22 (auto)). `netflix-dump-screens.mjs` ma kod na najwyższym poziomie, a `startSession` startuje prawdziwy Edge na kopii profilu; żywe checki są wyłączone. Test na tabeli sprawdza zachowanie wspólnej funkcji; test tekstu źródła sprawdza, że każde z dwóch miejsc woła tę funkcję i nie ma własnego filtru. Tak powrót starego filtru w jednym miejscu daje czerwień testu tego miejsca (verify (2)).
- `stopped` zwraca `null`, wyczerpanie prób rzuca. Wzór wywołania w `startSession`:

```js
const target = await waitForPageTarget(port, { stopped: () => Boolean(session.spawnError) }).catch((error) => {
  if (session.spawnError) return null;
  throw error;
});
if (session.spawnError) throw new Error(`msedge.exe did not start: ${session.spawnError.code ?? session.spawnError.message}`);
```

## Verification

**Commands:**
- `node --test tools/netflix-probe-common.test.mjs` -- expected: kod 0; nowe testy tabeli (17 wierszy), R6-c, R6-d i dwa testy źródła zielone. Pełne wyjście do logu z briefu etapu dev; zapisać ścieżkę, kod wyjścia i commit.
- `node --test tools/cdp.test.mjs` -- expected: kod 0 (tabela i `selectPageTarget` bez zmiany).
- `Select-String -Path tools/*.mjs -Exclude *.test.mjs -Pattern "\.type === 'page'"` -- expected: jedna linia, `cdp.mjs:68` (verify (3)).
- `git diff --stat afd322334ee67535765cedd322e5bcaf0792eb3a -- tools/cdp.mjs tools/fixtures/cdp-targets.json tools/MediaStation.Checks.psm1 tools/check-browserhost-*.ps1` -- expected: puste wyjście.
- Przypadek ujemny (task 5): trzy biegi `node --test tools/netflix-probe-common.test.mjs` na tymczasowej zmianie -- expected: kod 1 i czerwone testy z tasku 5; po `git checkout` czysty `git status`.
- `tools/run-gates.ps1` w tle, limit czasu 45 min lub więcej (ok. 31 min na ALDER) -- expected: ostatnia linia `GATE PASS`; `MAP ... gap=<n>` bez wzrostu względem `master`; nowe testy w `inventory\node.jsonl` (krok `selftests`).

**Live (not-applicable: live checks off):**
- `node tools/netflix-dump-screens.mjs --manual` pod `tools/live-run.ps1` na Edge 158 z profilem Netflixa: sonda bierze cel `about:blank`, nie `edge://sync-confirmation-dialog/`, i dochodzi do `01-entry` -- `not-applicable`, powód `live checks off`.
- Sonda `netflix-watch-panel-probe.mjs --manual` (przez `startSession`) na tym samym Edge: start bez błędu `no page target` -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: ready-for-dev

Etap planu (`bmad-build-auto`, trasa `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Baza `afd322334ee67535765cedd322e5bcaf0792eb3a`. Etap planu nie uruchomił testów ani bramki (brak logu `7.3-plan-test-<k>.log`) i nie zmienił kodu. Decyzje (auto): jedna wspólna funkcja `waitForPageTarget` w `netflix-probe-common.mjs` dla obu miejsc; test na tabeli plus test tekstu źródła każdego z dwóch miejsc; `osk-overlay-probe/run.mjs` tylko zapisany w Update DW-468.