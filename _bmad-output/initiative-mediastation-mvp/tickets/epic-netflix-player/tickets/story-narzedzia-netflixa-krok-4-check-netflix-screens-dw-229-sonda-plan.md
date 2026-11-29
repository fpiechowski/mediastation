---
title: 'Narzędzia Netflixa: krok 4 check-netflix-screens (DW-229), sonda wolnej sieci (DW-186) i wspólny klient CDP sond (DW-213)'
type: refactor
ticket: '12'
created: '2026-11-29'
status: built
baseline_revision: '1d7213f0362115b455511156167d17ee81b9091a'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [multiple-goals, oversized]
deferred:
  - summary: >-
      For a series, getMovieId may differ in shape from the id of the Episode key, so every series run of a sonde would end as another video.
    evidence: |-
      Only a live run on a series with a progress-card can settle it (live checks off by user decision 2026-11-29). DW-364 Update says so; if true it is medium.
    location: >-
      tools/netflix-probe-common.mjs (playingVideoId, resumeRule)
    severity: medium (unverified)
---

Maszyna planu: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona poleceniem z AGENTS.md 2026-11-29.

<intent-contract>

## Intent

**Problem:** Krok 4 `tools/check-netflix-screens.ps1` klika selektor zamknięcia, którego `/title/<jbv>` dziś nie ma (DW-229). `tools/probe-slow-netflix.mjs` podłącza się za późno i bez workerów (DW-186). Dwie sondy (`netflix-dump-screens.mjs`, `probe-slow-netflix.mjs`) mają własne klienty CDP obok wspólnego `Cdp` (DW-213). Sondy nie sprawdzają id grającego wideo (DW-364). `node --test` nie jest w żadnej bramce (DW-368).

**Approach:** Krok 4 bierze selektor i regułę z Back drivera dla `title`. Sonda wolnej sieci podłącza się do przeglądarki przez `/json/version` i `Target.setAutoAttach`. Cztery sondy używają jednego `Cdp` i jednej reguły `foreground.lock` z `tools/netflix-probe-common.mjs`. `tools/run-all-check-selftests.ps1` uruchamia też `node --test`. Bez żywego przebiegu: decyzja użytkownika 2026-11-29.

## Boundaries & Constraints

**Always:** Strażnik AD-1 w `Cdp.send` (`Runtime.enable`, `Input.*`) obejmuje każdą sesję. Każda zmieniona żywa kontrola i sonda ma przypadki `-SelfTest` albo `node --test` na atrapie. Ich pierwszy żywy przebieg czeka na zbiorczy odbiór na UM760. Ryzyko: kontrole po własnych testach padły w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10–11. Zachować CRLF. Commity po ścieżkach.

**Never:** Żaden żywy przebieg: `tools/check-netflix-screens.ps1`, sondy Netflixa, `check-smoke`, `check-netflix-dpad`, `check-netflix-pause`, aplikacja na Netflixie. Bez zmian w `web/`, `src/`, `config\`, `profiles\`, `_bmad/custom/`. Bez jednej implementacji powrotu pozycji i jednego `Stop-CouldNotRun`: reguła `stop-functions` w `tools/check-checks-module.ps1` sprawdza definicję w każdym skrypcie. Bez klienta `tools/osk-overlay-probe/run.mjs` (bilet nazywa cztery sondy). Bez zmiany celu seeku (DW-365). Bez sekcji `## Verification checks` i linii `Verification verdict:`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Krok 4, przycisk jest | `/title/<jbv>` ma element `CLOSE` drivera | klik; `modal`/false, potem `browse`/true | brak wpisu: `Problem` |
| Krok 4, przycisku nie ma | brak elementu `CLOSE` | `location.assign('/browse')`; tylko `browse`/true w nowym dokumencie | brak wpisu: `Problem` |
| Selektor drivera | `driver.ts` bez jednej linii `const CLOSE = '...'` | `VERDICT not applicable`, kod 2 przed startem | `Stop-CouldNotRun` |
| Wolna sieć, nowy cel | `Target.attachedToTarget` z `waitingForDebugger` | `Fetch.enable` na tej sesji, potem `Runtime.runIfWaitingForDebugger` | błąd `Fetch.enable`: licznik `fetchEnableFailed`, cel i tak wznowiony |
| Wolna sieć, worker | cel `worker`, `service_worker`, `shared_worker` | `Fetch.enable` i `continueRequest` na jego `sessionId`; bez `Runtime.evaluate` | jak wyżej |
| Wolna sieć, restart przeglądarki | gniazdo przeglądarki się zamyka | ponowne podłączenie przez `/json/version` do `--seconds` | — |
| Wolna sieć, blokada | `foreground.lock` trzymany | linia na stderr, kod 2, nic nie podłączone | — |
| Blokada | brak pliku / martwy `pid` / żywy `pid` / plik nieczytelny albo bez `pid` | wolna / wolna / trzymana / trzymana | — |
| Inne wideo (DW-364) | id `watch` z `getMovieId` różne od oczekiwanego | `NotApplicable`, tylko pauza, bez seeku | — |
| Id nieznane (DW-364) | brak API, dwa różne id, puste id | reguła ±15 s jak dziś, `videoId.check: 'unknown'` | — |
| `node --test` w bramce | `tools/*.test.mjs` jest | jeden wiersz `PASS|FAIL node --test`; FAIL daje kod 1 | brak `node.exe`: FAIL z powodem |

</intent-contract>

## Code Map

- `tools/check-netflix-screens.ps1` -- krok 4 l. 511–518; `$closeSelector` l. 498 (też kroki 3 i 6); `Get-SequenceMismatch` l. 363; `Stop-CouldNotRun` l. 116; preflight od l. 394. Brak `-SelfTest`.
- `web/page/drivers/netflix/driver.ts` -- tylko odczyt: `const CLOSE` l. 34; `onBack` l. 796–800: klik `CLOSE`, inaczej `navigate('/browse')`.
- `tools/netflix-probe-common.mjs` -- wspólny `Cdp` l. 149–198 (bez `sessionId`, zdarzeń i limitu czasu), `lockHeld` l. 252, `refuseOnBlocks`, `resumeFromModel` l. 393, `resumeRule` l. 428, `seekBackAndVerify` l. 443. Używają go `netflix-watch-bar-probe.mjs` (l. 575–591, 664) i `netflix-watch-panel-probe.mjs` (l. 169–185, 315).
- `tools/netflix-dump-screens.mjs` -- własne `Cdp`, `lockHolder` (czeka 240 min), `profileHeld`, `powershell`, robocopy. Kroki zrzutu bez zmian.
- `tools/probe-slow-netflix.mjs` -- własny `call` l. 118, pętla `/json/list` l. 204, `attach` l. 114. Kody 0/1.
- `tools/check-netflix-pause.ps1` l. 821–847 -- `$TitleIdExpression`, `Get-TitleId`: reguła id sesji `watch` (12.4, sprawdzona na żywo); l. 990–1000, 1325 -- wzór przypadku `-SelfTest` pod node.
- `tools/run-all-check-selftests.ps1` -- pętla l. 107–149, linia `SELFTESTS` l. 157.
- `tools/check-checks-module.ps1` l. 510–573 -- przypadki `selftest-runner-*`, lista `$mustList` l. 567.
- `tools/netflix-probe-common.test.mjs` -- wzór testów `node:test`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-186 l. 1945, DW-213 l. 2243, DW-229 l. 2429, DW-364 l. 3859, DW-365 l. 3868, DW-368 l. 3896.

## Tasks & Acceptance

**Execution:**
- [x] `tools/netflix-probe-common.mjs` -- `Cdp.send(method, params, { sessionId, timeoutMs })`; `on(method, fn(params, sessionId))` dla zdarzeń; `lockHolder(path = lockPath)` (null, `'unreadable'` albo pid) i `lockHeld` na nim; `playingVideoId` (reguła `$TitleIdExpression`); `resumeFromModel` zwraca `videoId` wpisu z zakładką; `resumeRule(before, atLoadS, playingId)` daje `videoId {expected, playing, check: same|other|unknown}`, a `other` to `mismatch` i `otherVideo`; `seekBackAndVerify` przy `otherVideo` tylko pauzuje -- DW-213, DW-364.
- [x] `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs` -- czytają `playingVideoId` przy starcie i przekazują do `resumeRule`; `videoId` w wyjściu JSON bez wartości id (tylko `check`) -- DW-364.
- [x] `tools/netflix-dump-screens.mjs` -- import `Cdp`, `NotApplicable`, `read`, `waitFor`, `lockHolder`, `profileHeld`, `profileProcessIds`, `powershell`, `EXCLUDED_DIRS`, `LIMIT_PATTERN`, `EDGE`, `BASE` z modułu wspólnego; usunąć kopie; czekanie na blokadę bez zmian -- DW-213.
- [x] `tools/probe-slow-netflix.mjs` -- `runProbe(options, deps)` z wejściem `deps` (`fetchJson`, `openCdp`, `lockHolder`, `log`); start tylko jako główny skrypt; podłączenie i workery jak w macierzy; `Runtime.evaluate` stanu tylko w sesjach `page`; kod 2 przy blokadzie; nagłówek: nowe ograniczenia i wzorzec do sprawdzenia w odbiorze -- DW-186, DW-213.
- [x] `tools/netflix-probe-common.test.mjs`, nowy `tools/probe-slow-netflix.test.mjs` -- przypadki macierzy na atrapie gniazda i atrapie `deps`: strażnik AD-1 z `sessionId`, ramka z `sessionId`, zdarzenia, limit czasu, zamknięcie, blokada (plik tymczasowy), id wideo, seek przy `other`; kolejność `setAutoAttach` → `Fetch.enable` → `runIfWaitingForDebugger`, `continueRequest` na tej samej sesji, restart, kod 2 i 1.
- [x] `tools/check-netflix-screens.ps1` -- `[switch]$SelfTest`; `Get-DriverCloseSelector`; `$TitleCloseExpression` (klik albo `location.assign('/browse')`, zwraca `click`/`navigate`); krok 4 rozgałęzia oczekiwane wpisy i zapisuje drogę w `measurements.jsonl`; `$closeSelector` z drivera w krokach 3, 4, 6; przypadki `-SelfTest`: selektor z prawdziwego `driver.ts` i z tekstów bez linii albo z dwiema, `Get-SequenceMismatch` dla obu dróg i ich zamiany, wyrażenie pod node na atrapie `document` (bez node: linia `info`, jak w kontroli pauzy); `-SelfTest` przed preflightem; opis kroku 4 w `.DESCRIPTION` -- DW-229.
- [x] `tools/run-all-check-selftests.ps1` -- po pętli: gdy są `tools/*.test.mjs` (bez podfolderów), jeden przebieg `node --test <pliki>` z limitem czasu; wiersz `PASS|FAIL node --test <s> s`; linia `SELFTESTS` z `+ node --test (<n> files)` po `editions`; `-List` bez zmian; opis w nagłówku -- DW-368.
- [x] `tools/check-checks-module.ps1` -- przypadki `selftest-runner-node-test`: folder z zielonym i z czerwonym `*.test.mjs` (kod 0 i 1, wiersze `PASS`/`FAIL node --test`); `check-netflix-screens` w `$mustList`; opis w nagłówku.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-368 `status: done 2026-11-29` z dowodem; `Update 2026-11-29 (auto)` dla DW-229, DW-186, DW-213, DW-364: co zrobiono offline, a pierwszy żywy przebieg „nie dotyczy: live checks off by user decision 2026-11-29”, nowy właściciel: zbiorczy odbiór na UM760; DW-213 nazywa też zakres poza biletem (`Stop-CouldNotRun`, powrót pozycji, selektory panelu poza sondami, `osk-overlay-probe`); DW-365 `Update`: bez kodu, cel seeku wymaga pomiaru na żywo.

**Acceptance Criteria:**
- Given gałąź biletu, when `tools/check-netflix-screens.ps1 -SelfTest` biegnie w 5.1 i 7, then każdy kończy się kodem 0, a sabotaż (zła linia `CLOSE` w kopii tekstu) daje FAIL przypadku.
- Given gałąź biletu, when `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` biegnie, then kod 0, a każdy wiersz macierzy sond ma przypadek.
- Given gałąź biletu, when `tools/run-all-check-selftests.ps1` biegnie w 5.1 i 7, then wyjście ma `PASS check-netflix-screens [5.1]`, `[7]` i `PASS node --test`, a kod to 0.
- Given gałąź biletu, when `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` biegną w 5.1 i 7, then każdy kończy się kodem 0 z przypadkami `selftest-runner-node-test`.
- Given rejestr po bilecie, when czytam DW-186, DW-213, DW-229, DW-364, DW-365, DW-368, then każdy ma `status: done` albo `Update 2026-11-29 (auto)` z powodem.
- Given live checks off by user decision 2026-11-29, when etap dev się kończy, then żaden żywy punkt `verify` nie biegł (krok 4 na żywo, sonda wolnej sieci z `check-smoke`, sondy panelu i paska kodem 0), a `## Implementation Notes` wymienia każdy jako „nie dotyczy” z tym powodem i z pierwszym przebiegiem w zbiorczym odbiorze na UM760.

## Implementation Notes

Dev 13.12, 2026-11-29, UM760 (host MediaStation, płyta F7BSI, EliteMini Series). Baza `1d7213f`.

Zmienione pliki (wszystkie CRLF, `git diff --stat` bez przepisanych plików):
- `tools/netflix-probe-common.mjs`: `Cdp.send(method, params, { sessionId, timeoutMs })`, `Cdp.on`, `Cdp.closed`; `lockHolder(path)` i `lockHeld` na nim; `playingVideoId`; `resumeFromModel` zwraca `videoId`; `resumeRule(before, atLoadS, playingId)` z `videoId {expected, playing, check}` i `otherVideo`; `redactVideoId`; `seekBackAndVerify` przy `otherVideo` tylko pauzuje.
- `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs`: czytają `playingVideoId` po starcie, `results.resume` przez `redactVideoId`, `otherVideo` to `NotApplicable`.
- `tools/netflix-dump-screens.mjs`: lokalne kopie `Cdp`, `NotApplicable`, `read`, `waitFor`, `lockHolder`, `profileHeld`, `profileProcessIds`, `powershell`, stałych usunięte (-131 linii); czekanie na blokadę bez zmian. Zmiana widoczna w wyniku: błąd odczytu strony niesie teraz opis wyjątku (jak w sondach 12.9 i 13.1), a końcowy `catch` dalej wycina adresy.
- `tools/probe-slow-netflix.mjs`: `runProbe(options, deps)`, `parseArguments`, start tylko jako skrypt główny; podłączenie przez `/json/version` i `Target.setAutoAttach`, kolejność `Fetch.enable` → zagnieżdżony `setAutoAttach` → `Runtime.runIfWaitingForDebugger`; zapas przez `Target.getTargets` po 300 ms dla celów sprzed startu; `Runtime.evaluate` stanu tylko w sesjach `page`; kod 2 przy blokadzie. Wzorzec żądań i autoattach przeglądarki do sprawdzenia w odbiorze: opisane w nagłówku pliku.
- `tools/check-netflix-screens.ps1`: `-SelfTest` (18 przypadków, przed preflightem), `Get-DriverCloseSelector`, `$TitleCloseExpression`, `Get-TitleCloseSteps`; krok 4 rozgałęziony na `click`/`navigate`; `$closeSelector` z drivera w krokach 3, 4, 6; preflight: `driver.ts` bez jednej linii `const CLOSE` to kod 2.
- `tools/run-all-check-selftests.ps1`: `Invoke-TimedChild` i `Write-RunVerdict` wyjęte z pętli; po pętli jeden przebieg `node --test <pliki>`; wiersz `PASS|FAIL node --test <s> s`; `SELFTESTS ... editions + node --test (<n> files)`.
- `tools/check-checks-module.ps1`: `selftest-runner-node-test-pass|fail|list`, `check-netflix-screens` w `$mustList`, opis w nagłówku.
- Testy: `tools/netflix-probe-common.test.mjs` (27 przypadków, było 16), nowy `tools/probe-slow-netflix.test.mjs` (11).
- `deferred-work.md`: DW-368 `status: done 2026-11-29`; `Update 2026-11-29 (auto)` dla DW-186, DW-213, DW-229, DW-364, DW-365.

Decyzje (auto), 2026-11-29:
1. `node --test tools/` z `verify` biletu nie działa w Node 24 (`v24.20.0`: argument to plik lub wzorzec, nie katalog; błąd `Cannot find module ...\tools`, także na `master`). Bramka w `run-all-check-selftests.ps1` przekazuje jawną listę plików `tools/*.test.mjs`, więc działa w Node 22 i 24.
2. Stan sesji `page` w sondzie wolnej sieci: ścieżki nadal bez id (`mask`), a `STATE` bez zmian.
3. `redactVideoId` zamiast ukrytego pola: wartości id są w obiekcie reguły tylko do porównania i nie trafiają do `results.json`.
4. Nowa linia `info` bez node w `-SelfTest` kontroli ekranów: `info: title close expression not run: node is not available`; na tej maszynie node jest, linii nie ma.

Punkty `verify` i planu, które biegłyby na żywo: nie dotyczy, powód: live checks off by user decision 2026-11-29. Dotyczy to: `tools/check-netflix-screens.ps1` na żywo z krokiem 4 zielonym; `tools/probe-slow-netflix.mjs` z `check-smoke` (wstrzymanie co najmniej jednego żądania zimnego startu, kod 0); sondy panelu i paska z kodem 0 na wspólnym kliencie. Pierwszy przebieg każdej z nich: zbiorczy odbiór na UM760. Ryzyko (epiki 10-11: kontrole po własnych testach padały w pierwszym żywym przebiegu co najmniej 6 razy): zostaje, bo pierwszy żywy przebieg nastąpi dopiero w odbiorze.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 37 findings — high 0, medium 1, low 33, false 2, maybe-false 1
- findings:
  - `[low]` `[patch]` Blind: a literal `\r` ended the first comment line of `netflix-probe-common.test.mjs` — removed.
  - `[low]` `[patch]` Blind, gap: the comments in the bar and panel probes read `ideoId.check` (a vertical tab from a shell escape in the edit) — fixed to `` `videoId.check` ``; the scan for control characters in `tools/` is clean.
  - `[low]` `[reject]` Blind, edge: `-status: open`/`+status: open` pairs in `deferred-work.md` — two lines that had LF-only endings in the original now end CRLF; no text changed, and `git diff --stat` stays 12 lines. Not worth a fix.
  - `[false]` `[reject]` Blind: the DW-368 `Update` stands before `status:` — DW-366 has the same order (Update, then `status: done`).
  - `[false]` `[reject]` Blind: the DW-368 `reason` still describes the old plan — the entry keeps its history; the `Update` states what was done and why `node --test tools/` was replaced by a file list.
  - `[low]` `[patch]` Blind, edge, gap: the main-script guard of `probe-slow-netflix.mjs` (node builds `import.meta.url` from the same argv path, so a mismatch is unlikely; the harm is a silent exit 0) compared paths as strings, so a case or junction difference gives a silent exit 0 — now `realpathSync` and lower case; a `node:test` case runs the file as a script (bad argument exit 1, silent port exit 1 or 2 with `"attaches":0`).
  - `[medium]` `[patch]` Blind, edge: `onAttached` took every target type (tab, browser, extension), which inflates `attaches` and `fetchEnableFailed` and hides a real Fetch failure — only `ATTACHABLE` types are counted and get `Fetch.enable`; the others pass their children on and are resumed; two tests.
  - `[low]` `[patch]` Blind, gap: the tests of `probe-slow-netflix` used fixed `setTimeout` times (60, 70, 700 ms) — they now wait for the call they depend on (`emitAfter`, polling, unref'd).
  - `[low]` `[patch]` Blind, gap: no case for the runner without `node.exe` — `selftest-runner-node-test-no-node` (PATH without node.exe: `FAIL node --test`, `node.exe not found`, exit 1).
  - `[low]` `[reject]` Blind: no case for a time-out of the node run — it goes through `Invoke-TimedChild`, which `selftest-runner-timeout` already covers for the checks; no new branch.
  - `[low]` `[reject]` Blind: step 4 passes on both routes, so a drift of `CLOSE` is quiet — by design (the plan's decision 2: the check follows the driver); the route is in `measurements.jsonl` as `title-close-route`.
  - `[low]` `[patch]` Blind, edge: a lost evaluate result made the check expect the navigate route and name the wrong cause — the evaluate is in a `try`; without a route the check records the `Problem` and does not wait on a guess.
  - `[low]` `[reject]` Blind: a throwing `Cdp.on` listener skips the later ones — the listeners of the probe throw only on an AD-1 bug, which must be loud; no test needed.
  - `[low]` `[patch]` Blind: the plan frontmatter and `## Auto Run Result` were stale — the Tasks are marked and the result is written in the Finalize.
  - `[low]` `[reject]` Blind: `playingVideoId` is read once and unknown ids leave the ±15 s rule silently — the plan's decision 4: not less than before, and `videoId.check: 'unknown'` shows it in the result.
  - `[maybe-false]` `[defer]` Blind, edge: for a series, `getMovieId` could differ in shape from the id of the `Episode:{"videoId":…}` key, so every series run would be `other` and not applicable — it can only be settled by a live run (already in the DW-364 `Update`); if true it is medium.
  - `[low]` `[reject]` Blind: `playingVideoId` checks `trim()` but returns the untrimmed string — the same rule as `$TitleIdExpression` (12.4, live); a padded id does not occur.
  - `[low]` `[patch]` Blind: test gaps (detach, `shouldStop`, `waitingForDebugger: false`) — three new cases (detach, Ctrl+C, a duplicate target that is not waiting).
  - `[low]` `[reject]` Blind: `autoattach-failed` makes the outer loop reconnect every 200 ms — a persistent refusal of `Target.setAutoAttach` ends the run by `--seconds`; no sign of it in CDP.
  - `[low]` `[patch]` Blind, edge: the lock is read once — read again before every connection; a case for a lock taken after the start (exit 2).
  - `[low]` `[reject]` Blind: the self-test case on the `onBack` regex breaks with a reformat — that is its job (a guard that step 4 copies the rule); the message names the cause.
  - `[low]` `[reject]` Blind: a throwing case aborts `Invoke-SelfTest` — the run ends non-zero with the error, which is a FAIL of the check too.
  - `[low]` `[patch]` Blind, gap: `}finally {` in `run-all-check-selftests.ps1` — put on its own line as in the file.
  - `[low]` `[reject]` Blind: added imports not in alphabetical order — cosmetic.
  - `[low]` `[reject]` Blind: steps 3 and 6 now read the selector from the driver under test — the plan's decision 2; the hard-coded copy was the cause of DW-229.
  - `[low]` `[reject]` Edge: the selector is read from `driver.ts` while the check runs the published build — the check already needs a current publish (preflight), and the plan names the source as the one place; a stale publish fails the step visibly.
  - `[low]` `[reject]` Edge: `check-checks-module` needs `node.exe` — the probes need it as well, UM760 has it, and the no-node case covers the runner.
  - `[low]` `[patch]` Edge: `process.env.LOCALAPPDATA` unset throws on import — `?? '.'` as in the old probe.
  - `[low]` `[patch]` Edge: auto-attach late for an existing target and the `getTargets` fallback attach it twice — `onAttached` skips a target that a session already holds (and still resumes it).
  - `[low]` `[patch]` Edge: `ws.send` can throw between the `readyState` check and the send, leaving an entry and a timer — a `try` removes both and rejects.
  - `[low]` `[patch]` Edge: a failure inside `onAttached` was swallowed without a trace — it logs `attach-error`.
  - `[low]` `[reject]` Edge: whitespace churn on `status:` lines — same as the first row.
  - `[low]` `[reject]` Edge: a `Movie:` key with extra fields gives `videoId` null — the keys are `Type:{"videoId":N}` (measured live 2026-11-27, comment in `resumeFromModel`); null leaves the old rule.
  - `[low]` `[reject]` Gap: `dump-screens` now reports the first 200 characters of an evaluate exception — only of its own expressions, as in the sondes of 12.9 and 13.1; the final `catch` still removes addresses.
  - `[low]` `[reject]` Intent: the live items of `verify` (step 4 on the page, the probe with `check-smoke`, the pattern of today's requests, the sondes with code 0) are not observed — by user decision 2026-11-29; the Implementation Notes, the plan and the DW entries say so.
  - `[low]` `[reject]` Intent: lock behaviour is one rule but differs by caller (dump waits, the others refuse) — documented in the module and in DW-213; the plan's decision 1.
  - `[low]` `[reject]` Intent: `node --test tools/` of the ticket text became a file list — decision 1 of the Implementation Notes; the form fails on Node 24 on `master` too.

## Design Notes

Decyzje (auto), 2026-11-29:
1. Wspólny klient to istniejący `tools/netflix-probe-common.mjs`, bez nowego pliku: dwie sondy już go używają. Reguła blokady zostaje ścisła (nieczytelny plik albo brak `pid` = trzymana; bez reguły 5 s i ponownego użycia `pid` z AGENTS.md), bo 8.11 odrzucił zmianę zachowania. Sonda zrzutów dalej czeka, inne odmawiają.
2. Krok 4 naśladuje `onBack` drivera dla `title`, a selektor czyta z `driver.ts`. Wtedy kontrola idzie tą samą drogą co pilot.
3. DW-368 w `run-all-check-selftests.ps1`, nie w tekście `merge_checks`: ta reguła już obejmuje każdą zmianę w `tools/`, a plik Leadów jest poza biletem.
4. DW-364 w kodzie: `getMovieId` sesji `watch` działa na żywo od 12.4 w kontroli pauzy. Nieznane id zostawia regułę ±15 s, więc sonda nie robi mniej niż dziś. DW-365 bez kodu.
5. Wzorzec żądań do sprawdzenia w odbiorze: `node tools/probe-slow-netflix.mjs --pattern "*://www.netflix.com/*" --hold-ms 0` loguje ścieżki bez wstrzymania.

Kolejność w sondzie wolnej sieci (`flatten`):

```js
await cdp.send('Target.setAutoAttach', { autoAttach: true, waitForDebuggerOnStart: true, flatten: true });
cdp.on('Target.attachedToTarget', async ({ sessionId, targetInfo }) => {
  await callOrNull('Fetch.enable', { patterns }, sessionId);
  await callOrNull('Target.setAutoAttach', { autoAttach: true, waitForDebuggerOnStart: true, flatten: true }, sessionId);
  await callOrNull('Runtime.runIfWaitingForDebugger', {}, sessionId);
});
```

## Verification

Przed handoffem dev (brief): `tools/run-all-check-selftests.ps1` w 5.1 i pwsh 7. `web/` bez zmian, więc bez `npm`; bez C#, więc bez `dotnet test`.

**Commands:**
- `node --check` dla `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs`, `tools/probe-slow-netflix.mjs`, `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs` i obu plików testów -- expected: kod 0 każdy.
- `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-netflix-screens.ps1 -SelfTest` -- expected: kod 0, bez linii `info: ... node is not available`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, to samo z `tools/check-run-entries.ps1`, i oba przez `pwsh -NoProfile -File` -- expected: kod 0 każdy.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: kod 0, `SELFTESTS PASS`, wiersz `PASS node --test`.
- `git diff --stat` -- expected: liczba linii zgodna ze zmianą (CRLF zachowany).

**Manual checks (if no CLI):**
- `git status --short` -- expected: brak zmian poza plikami z Tasks.
## Auto Run Result

Status: built (Dev 13.12, 2026-11-29, ran on UM760: host MediaStation, płyta F7BSI, EliteMini Series). Wywołanie: `13.12 full`. Wcześniej: Plan 13.12 (ready-for-dev, ostrzeżenia `multiple-goals`, `oversized`).

Zmiana: krok 4 `check-netflix-screens.ps1` idzie drogą `onBack` drivera (klik `CLOSE`, inaczej `location.assign('/browse')`), selektor z `driver.ts`, `-SelfTest` (18 przypadków); `probe-slow-netflix.mjs` podłącza się przez `/json/version` i `Target.setAutoAttach`, trzyma żądania także workerów (`runProbe(options, deps)`, 17 przypadków na atrapie); cztery sondy mają jeden `Cdp` (sesje, zdarzenia, limit czasu, strażnik AD-1) i jedną regułę `foreground.lock`; sondy paska i panelu sprawdzają id grającego wideo (DW-364); `run-all-check-selftests.ps1` uruchamia `node --test` na plikach `tools/*.test.mjs`.

Pliki:
- `tools/netflix-probe-common.mjs`, `tools/netflix-probe-common.test.mjs` (27 przypadków): wspólny klient, `lockHolder`, id wideo.
- `tools/netflix-watch-bar-probe.mjs`, `tools/netflix-watch-panel-probe.mjs`: id wideo i `redactVideoId`.
- `tools/netflix-dump-screens.mjs`: import wspólnego klienta zamiast kopii (-131 linii).
- `tools/probe-slow-netflix.mjs`, `tools/probe-slow-netflix.test.mjs` (nowy): podłączenie przez przeglądarkę i testy na atrapie.
- `tools/check-netflix-screens.ps1`: krok 4 i `-SelfTest`.
- `tools/run-all-check-selftests.ps1`, `tools/check-checks-module.ps1`: bramka `node --test` i jej przypadki (`selftest-runner-node-test-pass|fail|list|no-node`).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-368 `done 2026-11-29`; `Update 2026-11-29 (auto)` dla DW-186, DW-213, DW-229, DW-364, DW-365.

Przegląd (thorough, 4 soczewki): 37 uwag, high 0, medium 1, low 33, false 2, maybe-false 1. Poprawki (patch): 15 uwag (typ celu w `onAttached`, strażnik skryptu głównego, ponowne sprawdzenie blokady, duplikat celu, `ws.send`, `LOCALAPPDATA`, wyjątek `evaluate` w kroku 4, testy bez stałych czasów, przypadki detach/Ctrl+C/blokada/uruchomienie jako skrypt/brak node, literówka i znak sterujący w komentarzach, `}finally`). Odroczone (defer): 1, `getMovieId` serialu a id wpisu `Episode` (`maybe-false`, medium, rozstrzyga tylko żywy przebieg; już w DW-364). Odrzucone (reject): 21 z powodami w `## Review Triage Log`.

Follow-up review recommended: false (jedna poprawka medium: typ celu; zero high).

Weryfikacja (UM760, po poprawkach z przeglądu; wszystkie kody 0):
- `node --check` dla 5 plików sond i 2 plików testów.
- `node --test tools/netflix-probe-common.test.mjs tools/probe-slow-netflix.test.mjs`: 44 testy, 0 błędów.
- `tools/check-netflix-screens.ps1 -SelfTest` w Windows PowerShell 5.1 i pwsh 7: `SELFTEST PASS: 18 cases`, bez linii `info`.
- `tools/check-checks-module.ps1` w 5.1 i 7: `All module cases passed` (z `selftest-runner-node-test-*`); `tools/check-run-entries.ps1` w 5.1 i 7: `All Get-RunEntries cases passed`.
- `tools/run-all-check-selftests.ps1` w 5.1 i 7: `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files)`, `PASS check-netflix-screens [5.1]` i `[7]`, `PASS node --test`.
- `node --test tools/` z `verify` biletu: nie działa w Node 24 (`v24.20.0`, także na `master`); bramka używa listy plików.
- Punkty żywe (krok 4 na stronie, sonda wolnej sieci z `check-smoke`, sondy paska i panelu z kodem 0): nie dotyczy, live checks off by user decision 2026-11-29; pierwszy przebieg: zbiorczy odbiór na UM760.

Ryzyka: kontrole po własnych testach padły w pierwszym żywym przebiegu co najmniej 6 razy w epikach 10-11, a ta zmiana nie ma żadnego żywego przebiegu. Najbardziej niepewne: (1) czy auto-attach przeglądarki dociera do celów sprzed startu sondy i czy domyślny wzorzec żądań pasuje do dzisiejszego Netflixa; (2) czy dzisiejsze `/title/<jbv>` idzie drogą `navigate`, a sekwencja `title`, `browse` przechodzi; (3) czy `getMovieId` serialu zgadza się z id wpisu `Episode`. Atrapy sprawdzają kolejność wywołań i routing sesji, nie semantykę prawdziwego CDP.