---
title: 'Sondy Node używają wspólnej reguły celu strony selectPageTarget (DW-468, część sond)'
type: refactor
ticket: '3'
created: '2026-12-22'
status: built
baseline_revision: afd322334ee67535765cedd322e5bcaf0792eb3a
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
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

### 2026-12-22 — Review pass
- verdicts: 22 findings — high 0, medium 5, low 14, false 3, maybe-false 0
- findings (lenses in the order blind-hunter, edge-case-hunter, verification-gap, intent-alignment; the lens `verification-gap` reported 1 gap finding and 2 other findings):
  - `[medium]` `[patch]` blind: the source test of `netflix-probe-common.mjs` cannot fail, because `/waitForPageTarget\(/` matches the definition — real (`assert.match(source, /waitForPageTarget\(/)` on the whole file). Patched: the call is looked for as `await waitForPageTarget(` in the body of `startSession` only (commit `e4957791cffb8e0555f2c3042cb5409189841abf`).
  - `[low]` `[reject]` blind: nothing tests the `spawnError` precedence in `startSession` — `startSession` starts a real Edge on a copy of the Netflix profile (live checks off); a test needs an injected `spawn`, which is more than a direct correction. The code keeps the order of the old code (`spawnError` first, then `no page target`); the plan decided a test on the source text.
  - `[low]` `[reject]` blind: `waitForPageTarget` retries on any error, `fetch` has no `reply.ok` check and no timeout — the old loop swallowed every error too (`.then(…, () => null)`) and had no timeout; the plan keeps the wait loop as it was (Boundaries, 120 tries, 500 ms).
  - `[low]` `[reject]` blind: `netflix-dump-screens.mjs` does not stop early on a start error of Edge — the old script did not either (no `error` listener; 120 tries); the ticket leaves the rest of the script unchanged.
  - `[false]` `[reject]` blind: the error text changed and a caller may match the old one — `grep -rn "no page target"` over `tools`, `web` and the code finds no matcher of the old text outside the tests of this change; `osk-overlay-probe/run.mjs:780` has its own text and its own client.
  - `[low]` `[reject]` blind: the DW-468 entry is half updated (`location`, `reason` say eight places) — the plan prescribes exactly the owner change and one Update line; the Update line names what migrated and what stays; the entry stays `open` for the checks.
  - `[low]` `[reject]` blind: the Update line holds a commit SHA and the number 17 — the plan asks for the SHA of the code commit; the SHA is the commit that holds the code and does not change on a merge of the branch (no squash in the Epic Lead flow); the number is the count at 2026-12-22.
  - `[low]` `[reject]` blind: mixed API (`null`, target, throw), `tries: 0` gives `no try`, sleep before the first try — the sleep first is the order of the old loop; `tries` below 1 is not reachable from the two callers.
  - `[medium]` `[patch]` edge: same root as the first blind finding (call assertion satisfied by the definition) — patched with it (commit `e4957791`).
  - `[medium]` `[patch]` edge: `OWN_PAGE_FILTER` matches only the literal `.type === 'page'` — real (a destructured, bracketed, `!==` or `startsWith('devtools://')` filter passes). Patched: the pattern covers `type === 'page'`, `type !== 'page'`, `['type']` and `startsWith('devtools:` / `startsWith('edge:` (commit `e4957791`).
  - `[low]` `[patch]` edge: a table that is JSON but has no `cases` array makes `for…of undefined` throw at the load of the file — real but small. Patched: `Array.isArray(cases) ? cases : []`; the first test of the section stays red for it.
  - `[low]` `[patch]` edge: the comment says the reason is the message of `selectPageTarget`, but it can be the error of the fetch — real (the comment was wrong). Patched: the comment now says the reason is the message of the last failed try.
  - `[low]` `[reject]` edge: the default `fetchList` has no timeout, so a stalled request blocks the wait — the old loop had the same property; the plan keeps the loop.
  - `[low]` `[reject]` edge: a chosen target with no `webSocketDebuggerUrl` is not retried — the old filter picked such a target too; `selectPageTarget` is the rule and is not changed here.
  - `[low]` `[reject]` edge: `netflix-dump-screens.mjs` passes no `stopped` — duplicate of the third blind finding.
  - `[medium]` `[patch]` gap: the adoption of `waitForPageTarget` by `startSession` is checked by a source assertion that its own definition satisfies — same root as the first blind finding; patched with it. A behavioural test of `startSession` (injected `spawn` and `fetch`) is not added: it needs a change of `startSession`'s signature and a fake Edge, and the live checks are off.
  - `[low]` `[reject]` gap (other): `tools/osk-overlay-probe/run.mjs:323` keeps the old filter — the ticket's Never list excludes it (own CDP client, DW-213, DW-225) and the DW-468 Update names it.
  - `[false]` `[reject]` gap (other): the Update line must name the right commit — checked: `7eaadb82392665873e011a96c61aa57cc2a632f6` is the commit that holds the code of the two probe files; later commits change only the tests and one comment.
  - `[low]` `[reject]` intent: the table tests exercise the helper, not the two call sites — the call sites need an Edge on a copy of the profile (live checks off) or run at the top level of the script; the plan decided one shared function with a table test plus a source test of each place (Design Notes).
  - `[medium]` `[patch]` intent: the negative case is caught only for the literal spelling of the old filter — same root as the second edge finding; patched with it.
  - `[false]` `[reject]` intent: a third site (`waitForPageTarget`) and a retry on a refusal of `selectPageTarget` are a change of the failure semantics — the matrix rows R6-b and R6-c ask for exactly that (the wait goes on until the last try; the error after the last try starts with `no page target`).
  - `[low]` `[reject]` intent: the grep of verify (3) and `osk-overlay-probe/run.mjs:323` — duplicate of the gap lens' other finding.
- routes: patch 2 medium entries (call assertion; filter spellings) and 2 low entries; no `intent_gap`, no `bad_plan`, no `defer`.
- after the patch: `node --test tools/netflix-probe-common.test.mjs` exit 0, 89 tests (log `%TEMP%\mediastation-briefs\7.3-dev-test-3.log`); the three negative cases run again on the patched tests: (i) and (ii) red with the source test of their place only, (iii) red with the 13 table rows, the no-address test and the source test of `netflix-probe-common.mjs`; `git status --short -- tools` empty after each.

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

**Record (Dev 7.3, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-22; code commits `7eaadb82392665873e011a96c61aa57cc2a632f6` and `e4957791cffb8e0555f2c3042cb5409189841abf`):**
- `node --test tools/netflix-probe-common.test.mjs` -- run 1 on `7eaadb82`: exit 0, 89 tests, 89 pass (log `%TEMP%\mediastation-briefs\7.3-dev-test-1.log`); run 3 on the patched tests, before commit `e4957791`: exit 0, 89 tests, 89 pass (log `%TEMP%\mediastation-briefs\7.3-dev-test-3.log`). No red test.
- `node --test tools/cdp.test.mjs` -- on `7eaadb82`: exit 0, 77 tests (log `%TEMP%\mediastation-briefs\7.3-dev-test-2.log`). No red test.
- `Select-String -Path tools/*.mjs -Exclude *.test.mjs -Pattern "\.type === 'page'"` -- on `7eaadb82`: one line, `cdp.mjs:68`.
- `git diff --stat afd322334ee67535765cedd322e5bcaf0792eb3a -- tools/cdp.mjs tools/fixtures/cdp-targets.json tools/MediaStation.Checks.psm1 tools/check-browserhost-*.ps1` -- on `7eaadb82`: empty output (exit 0).
- Negative cases (i), (ii), (iii) (`%TEMP%\mediastation-briefs\7.3-negative.mjs`), on `7eaadb82` and again on `e4957791`: each exit 1 with the red tests named in Implementation Notes and the Review Triage Log; `git status --short -- tools` empty after each.
- `tools/run-gates.ps1 -LogDir %TEMP%\mediastation-briefs\7.3-gate-logs`, in the background (time limit 3600 s), on code commit `e4957791` (HEAD `ce27c0d8` adds only plan text): exit 0, last line `GATE PASS`, 3292 s with the wait for the gate mutex (another session's gate held it); log `%TEMP%\mediastation-briefs\7.3-dev-gate.log`. Lines: `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=229 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `MAP covered=33 live-only=252 gap=0` (`gap` cannot grow above 0), `GATE PASS`. The new tests of the section 7.3 are in `inventory\node.jsonl`. No red step.
- I/O matrix: R6-a and R6-b are the 17 table tests, R6-c and R6-d have one test each, R6-e is the negative cases and the two source tests; each ran and passed in the run above.

**Live (not-applicable: live checks off):**
- `node tools/netflix-dump-screens.mjs --manual` pod `tools/live-run.ps1` na Edge 158 z profilem Netflixa: sonda bierze cel `about:blank`, nie `edge://sync-confirmation-dialog/`, i dochodzi do `01-entry` -- `not-applicable`, powód `live checks off`.
- Sonda `netflix-watch-panel-probe.mjs --manual` (przez `startSession`) na tym samym Edge: start bez błędu `no page target` -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built

Dev 7.3 (`bmad-build-auto`, trasa `full`, review `thorough`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Baza `afd322334ee67535765cedd322e5bcaf0792eb3a`.

- Summary: both probe places take the page target from the new `waitForPageTarget` (`netflix-probe-common.mjs`), which calls `selectPageTarget` of `cdp.mjs`; the old DW-409 filter is gone from both. A table test reads `tools/fixtures/cdp-targets.json` (17 rows) and tests of the source text pin the call in `startSession` and in `netflix-dump-screens.mjs`. DW-468 has the Update line, owner `checki z migracją DW-404`, status `open`.
- Files changed: `tools/netflix-probe-common.mjs` (export `waitForPageTarget`; `startSession` uses it with `stopped` tied to `spawnError`), `tools/netflix-dump-screens.mjs` (`pageTarget()` and its loop replaced by `waitForPageTarget(CDP_PORT)`), `tools/netflix-probe-common.test.mjs` (section 7.3: table, R6-c, R6-d, no-address test, two source tests), `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-468 owner and Update), this plan.
- Commits: `7eaadb82392665873e011a96c61aa57cc2a632f6` (code and tests), `f3672644d42a3b8e9d6b60d87e3848a474f9533f` (DW-468), `e4957791cffb8e0555f2c3042cb5409189841abf` (review patch), plan commits `6856bcec` and `ce27c0d8`; later plan commit with this result.
- Review (4 lenses, 22 findings: high 0, medium 5, low 14, false 3): patches applied: 2 medium entries (the call is looked for in the body of `startSession`, not in the whole file; the filter pattern covers more spellings) and 2 low (guard for a table without `cases`; the comment on the reason). Deferred: none (`deferred: []`, no `DW-NEW-7.3-<k>` entry). Rejected: 13 low and 3 false, each with its reason in the Review Triage Log (among them: no test of the `spawnError` precedence, no timeout in the fetch and no `stopped` in the dump script, all as in the old loop; `osk-overlay-probe/run.mjs:323` outside the scope by the ticket).
- Follow-up review recommendation: `true` (2 medium entries patched). Unverified risk: the wiring of `startSession` (`stopped`, the `.catch` and the order `msedge.exe did not start` before `no page target`) is pinned only by tests of the source text; no test runs it, because it starts a real Edge on a copy of the profile (live checks off).
- Verification performed: see the Record under `## Verification`; `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6441 failed=0 skipped=0`, `RUNNER node passed=229 failed=0 skipped=0`. The two live items are `not-applicable`, reason `live checks off`.
- Residual risks: the follow-up risk above; the two live probes on Edge 158 (`about:blank` instead of `edge://sync-confirmation-dialog/`) were not run; the five `check-browserhost-*.ps1`, `Start-CheckBrowser` and `osk-overlay-probe/run.mjs:323` keep the old filter (DW-468 stays `open`).

## Independent review

Review 7.3 (`bmad-review`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), 2026-12-22. Diff gałęzi do bazy `afd322334ee67535765cedd322e5bcaf0792eb3a` (`git merge-base --is-ancestor` exit 0). Soczewki: adversarial (15 uwag), edge-case-hunter (10 uwag, w tym 2 `claim`), verification-gap (2 uwagi `regression-gap`). Sekcja przeglądu dev i ryzyko z `## Auto Run Result` nie były wejściem soczewek.

**Patch** (commit `bf3414bb`):
- Okablowanie `startSession` (`stopped`, `.catch`, kolejność `msedge.exe did not start` przed `no page target`) było przypięte tylko testem tekstu źródła (verification-gap 1 i 2, adversarial 3, edge 5). Teraz jest w nowym eksporcie `waitForSessionTarget(port, session, options)`; `startSession` woła `const target = await waitForSessionTarget(port, session);`. Trzy testy zachowania na sztucznej sesji, bez Edge: błąd startu przed pierwszą próbą (bez pobrania listy), błąd startu w czasie próby (przy `tries` 1 i 5; jedna próba, komunikat startu, bez `no page target`), bez błędu startu (cel albo `no page target after 1 tries:`).
- Usunięta straż `if (!target)` wraca w `waitForSessionTarget` jako `no page target: the wait was stopped` (adversarial 2).
- Powód błędu mógł nieść tekst odpowiedzi: `SyntaxError` z `reply.json()` cytuje treść (adversarial 13, edge `claim` 2). Nowy eksport `pageTargetReason`: odpowiedź, która nie jest JSON, daje tylko `the reply of /json/list is no JSON`; adres w innym komunikacie zmienia się na `<address>`; dochodzi `cause.code` błędu fetch, np. `fetch failed (ECONNREFUSED)` (adversarial 9). Test na treści HTML z adresem Netflixa.
- Testy źródła: ciało `startSession` musi mieć oba końce, inaczej test jest czerwony (adversarial 4); linie, które są tylko komentarzem, nie liczą się jako wywołanie (edge 6, adversarial 5); wywołanie jest szukane z przypisaniem do `target`, a `Cdp.open(target.webSocketDebuggerUrl, 'account-manual')` musi być w tym samym miejscu.

**Defer:**
- `DW-NEW-7.3-1` (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`, commit `971f0cff`, owner ticket 7.5): pętla czekania sond nie ma zabezpieczeń pętli `openServiceProfile`: cel bez `webSocketDebuggerUrl` nie jest kolejną próbą (adversarial 1, edge 1, edge `claim` 1); brak limitu czasu `fetch` dla `/json/list` i `/json/version` (adversarial 8 i 15, edge 2); wyjście Edge bez zdarzenia `error` nie kończy czekania (adversarial 11, edge 3); `netflix-dump-screens.mjs` bez nasłuchu `error` i bez `stopped` (adversarial 7, edge 4); dwie pętle czekania zamiast jednej w `cdp.mjs` (adversarial 10). Stara pętla miała te same braki, a plan zostawił zachowanie pętli bez zmiany (Boundaries).

**Reject:**
- Sprawdzenie `tries` (adversarial 12, edge 8): oba wywołania dają wartość domyślną 120; wartość poniżej 1 nie przychodzi z kodu.
- Więcej pisowni w `OWN_PAGE_FILTER` (adversarial 6, edge 7): to zakaz tekstowy w dwóch plikach sond, uzupełnienie testów zachowania; kolejne pisownie (`'page' === t.type`, `.includes`) to zgadywanie bez końca. Zachowanie wspólnej funkcji sprawdzają testy tabeli.
- `assert.equal(found, selectPageTarget(row.targets))` (adversarial 14): Always planu wymaga tego samego obiektu co `selectPageTarget`; asercja to zapisuje. Ponowienie po odmowie sprawdza R6-c.

**Przypadki ujemne na poprawce** (skrypt `%TEMP%\mediastation-briefs\7.3-review-negative.ps1`, każdy osobno, potem `git checkout -- tools/netflix-probe-common.mjs`): (a) bez `stopped` w `waitForSessionTarget`: exit 1, czerwone dwa testy błędu startu; (b) `.catch` bez gałęzi `spawnError`: exit 1, czerwony test błędu startu w czasie próby; (c) bez straży `!target`: exit 0 (straż jest nieosiągalna: `null` przychodzi tylko z `stopped`, a wtedy `spawnError` rzuca wcześniej; zostaje jako obrona); (d) `startSession` woła `waitForPageTarget(port)`: exit 1, czerwony test źródła `netflix-probe-common.mjs`; (e) surowy powód błędu: exit 1, czerwony test „no JSON”. `git status --short -- tools` puste po wszystkich.

**Weryfikacja** (ran on ALDER):
- `node --test tools/netflix-probe-common.test.mjs` na poprawce: exit 0, 93 testy, 93 pass (log `%TEMP%\mediastation-briefs\7.3-review-test-1.log`).
- `node --test tools/cdp.test.mjs`: exit 0, 77 testów, 77 pass (log `%TEMP%\mediastation-briefs\7.3-review-test-2.log`).
- `Select-String -Path tools/*.mjs -Exclude *.test.mjs -Pattern "\.type === 'page'"`: jedna linia, `cdp.mjs:68`.
- `git diff --stat afd322334ee67535765cedd322e5bcaf0792eb3a -- tools/cdp.mjs tools/fixtures/cdp-targets.json tools/MediaStation.Checks.psm1 tools/check-browserhost-*.ps1`: puste.
- `netflix-dump-screens.mjs` bez `MS_FOREGROUND_LOCK_OWNER` i bez `--manual`: odmowa `not-under-runner` (test w pliku testów zielony).
- Bramka `tools/run-gates.ps1` w pwsh 7, na `274555e3` (kod jak w `bf3414bb`): bieg 1 (`-Ref 7.3-review`) zatrzymany przez limit czasu narzędzia (60 min, z czekaniem na mutex), could-not-run, log `%TEMP%\mediastation-briefs\7.3-review-gate-run1-killed.log`; bieg 2 (`-Ref 7.3-review-2`) `GATE FAIL`: `FAIL dotnet-test`, `failed: MediaStation.Core.Tests.TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (`took 00:00:03.4961743`), przyczyna poza kodem (DW-494, granica czasu ściennego przy obciążeniu; gałąź nie zmienia C#), linia Update w DW-494 (commit `274555e3`), log `%TEMP%\mediastation-briefs\7.3-review-gate-run2-fail.log`; bieg 3 (`-Ref 7.3-review-3`) zatrzymany przez limit czasu narzędzia w kolejce mutexu, could-not-run; bieg 4 (`-Ref 7.3-review-4`, proces odłączony) exit 0, ostatnia linia `GATE PASS`, log `%TEMP%\mediastation-briefs\7.3-review-gate.log`. Linie: `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3813 failed=0 skipped=0`, `RUNNER vitest passed=2476 failed=0 skipped=0`, `RUNNER vitest-edge passed=112 failed=0 skipped=0`, `RUNNER node passed=233 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`, `MAP covered=33 live-only=252 gap=0` (bez wzrostu `gap`). Nowe testy są w `inventory\node.jsonl`.
- Żywe pozycje verify: `not-applicable`, powód `live checks off`.