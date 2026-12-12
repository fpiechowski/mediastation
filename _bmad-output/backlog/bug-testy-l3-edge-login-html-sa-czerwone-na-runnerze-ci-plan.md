---
title: 'Testy L3 login.html przesuwają zegar strony względem chwili zatrzymania zegara, nie do stałych 11 000 ms'
type: bugfix
ticket: '36'
created: '2026-12-12'
status: built
baseline_revision: '35b4ee526fd77659590cdd5a2db1308db819dc57'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: []
deferred:
  - summary: >-
      DW-NEW-backlog-36-1: Przyczyna `cdp timeout: Page.navigate` w L3 na runnerze CI nie jest widoczna w logu bramki; ticket 36 jej nie naprawia.
    evidence: |-
      Próba 2 biegu CI 48968758560: `netflix-watch.edge.test.ts > L3 watch: watch-skip-intro.html` padł na `cdp timeout: Page.navigate` (`tools/cdp.mjs:302`). Log bramki ma tylko podsumowanie, CI nie zapisuje logu vitest-edge jako artefaktu, na ALDER nie da się tego odtworzyć.
    location: >-
      web/page/edge/harness.ts:706, tools/cdp.mjs:302, .github/workflows/ci.yml
    severity: medium
---

<intent-contract>

## Intent

**Problem:** Na runnerze CI (bieg 48968758560, Edge 158.0.4370.61) 4 przypadki suity „L3 browsing: login.html” są czerwone w obu próbach, a raz `watch-skip-intro.html` pada na `cdp timeout: Page.navigate`. Przez to bramka `ci.yml` i `release.yml` jest czerwona i blokuje `v0.4.0-dev.3`.

**Approach:** Przyczyna 1 (login): test przesuwa zegar strony do stałej wartości 11 000 ms, a termin 10 s runtime liczy od pierwszego sprawdzenia ekranu, które na wolnej maszynie przychodzi po 1 000 ms zegara strony. Test zatrzymuje zegar strony zaraz po `hello`, czyta jego wartość i przesuwa zegar względem niej. Przyczyna 2 (`Page.navigate`) jest inna i nie ma dowodu w logu; ten ticket jej nie naprawia, zapisuje ją jako wpis DW i follow-up (decyzje niżej).

## Boundaries & Constraints

**Always:**
- Maszyna: plan na ALDER (`ALDER`, płyta `B760 Pro RS/D4`, Edge 159.0.4402.55). Dev identyfikuje maszynę ponownie przed weryfikacją i zapisuje ją w planie.
- Zmiany tylko w `web/page/edge/page-steps.ts`, `web/page/edge/netflix-browsing.edge.test.ts`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` i w tym planie.
- 4 nazwy przypadków suity „L3 browsing: login.html” zostają bez zmian (`tools/coverage-map.json:1090` mapuje pierwszą z nich na `check-netflix-screens#8`).
- Asercje o produkcie zostają te same: brak `screen`, ringu i obsługi Back przed terminem; `{ name: 'error', root: true }` po terminie; ring na `continue-button`; `none` na strzałkach (kryterium 4).
- Live checks off: tylko Edge `--headless=new` na fixturach (AD-18, AD-19). Każdy punkt żywy: `not-applicable`, powód `live checks off`.

**Never:**
- Bez ponawiania przypadku lub kroku, bez dłuższego czekania zegarowego (`ANSWER_LIMIT_MS`, `DEFAULTS` w `harness.ts`, limity w `tools/cdp.mjs` zostają bez zmian).
- Bez zmian w `web/page/runtime/`, w driverze, w fixturach (`web/page/drivers/netflix/fixtures/*`), w `.github/workflows/*`, w `tools/run-gates.ps1`, w `tools/coverage-map.json` i w `tools/cdp.mjs`.
- Bez `skip`, `todo`, `fails` i bez zmian w liście kroków bramki (kryterium 6).
- Nie dotykać `.nimbalyst/trackers/*` ani innych plików w `_bmad-output/backlog/`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Szybka maszyna (ALDER) | `hello` przy ~80–100 ms zegara strony, termin startuje przy ~130–150 ms | przed terminem (9 500 ms) brak `screen`; po przesunięciu do `held + 100 + 10 000 + 1 000` jest `{error, root:true}` | brak |
| Późny start terminu (wymuszony) | fixture z `<script>`, który blokuje wątek strony 1 500 ms przed `<body>`; termin startuje przy ≥ 1 500 ms | `held` ≥ 1 500; przed 9 500 ms brak `screen`; po `held + 11 100` jest `{error, root:true}` | stary kod (cel 11 000 ms): `no page message for the predicate in 15000 ms; got: hello` |
| Zegar już za 9 500 ms | `held` > 9 500 (start strony trwał > 9,4 s) | przypadek czerwony z komunikatem `the page clock is at … ms, past 9500 ms` z `advancePageClock` | bez obejścia: to błąd środowiska, widoczny w logu |

</intent-contract>

## Code Map

- `web/page/runtime/screen.ts:71-99` -- tylko do odczytu. `check()` stawia timer terminu (`UNRECOGNIZED_AFTER_MS` = 10 000) przy pierwszym sprawdzeniu bez rozpoznania. Pierwsze sprawdzenie to timer `SCREEN_CHECK_MS` = 100 ms od startu runtime (`schedule()`, linia 99) albo tik `TICK_MS` = 250 ms. Eksportuje `SCREEN_CHECK_MS` i `UNRECOGNIZED_AFTER_MS` (test może je importować; precedens importu źródła: `netflix-playback.edge.test.ts` importuje `../drivers/netflix/player-model.fixture`).
- `web/page/runtime/runtime.ts:247-249` -- tylko do odczytu. `hello()` idzie synchronicznie tuż przed `watchScreens(...)`, więc start runtime ≤ chwila, w której test widzi `hello`.
- `web/page/edge/page-steps.ts:146-180` -- `pageClock` i `advancePageClock` (polityka `advance` z budżetem; po budżecie zegar strony stoi). Tu dochodzi `holdPageClock`.
- `web/page/edge/netflix-browsing.edge.test.ts:64-69` -- `start(file, url)`: dostaje opcjonalny `edit`, przekazany do `run.openFixture({ ..., edit })` (`OpenFixtureOptions.edit` już istnieje, `harness.ts:652-663`).
- `web/page/edge/netflix-browsing.edge.test.ts:482-550` -- suita login: stałe `BEFORE_TERM_MS = 9_500`, `AFTER_TERM_MS = 11_000`, komentarz 484–486, 4 przypadki.
- `web/page/edge/harness.ts:688-717, 762-788` -- tylko do odczytu. `navigateAndLoad` (`Page.navigate` z `callLimit` = `loadTimeoutMs` = 15 000 ms) i `waitMessage` (limit 15 000 ms zegara ściany; budzi się na wiadomość).
- `tools/cdp.mjs:287-304` -- tylko do odczytu. `send` z `timeoutMs`: źródło `cdp timeout: Page.navigate`.
- `web/page/edge/netflix-watch.edge.test.ts:99-104, 313-320` -- tylko do odczytu. `start` przypadku `watch-skip-intro.html`: nowy Edge, `openFixture` pod `/watch/1`; plik nie używa wirtualnego zegara.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- nowy wpis `### DW-NEW-backlog-36-1: …` na końcu pliku (ostatni wpis to DW-490).

## Tasks & Acceptance

**Execution:**
- [x] `web/page/edge/netflix-browsing.edge.test.ts` -- NAJPIERW, na starym kodzie: `start` dostaje parametr `edit?: (html: string) => string` i przekazuje go do `openFixture`. Dodaj w suicie login piąty przypadek `fixtureCase(['login.html'], 'reports the screen error after the term also when the first screen check of the runtime comes late', ...)`: `edit` wstawia przed `<body>` skrypt `<script>{const t=performance.now();while(performance.now()-t<1500){}}</script>` (stała `LATE_START_MS = 1_500`; rzuć błąd, gdy w fixture nie ma `<body>`), potem te same kroki co przypadek 1 ze starym celem `AFTER_TERM_MS`. Uruchom go (komenda V2) i zapisz czerwony wynik i log -- dowód kryterium 3 „przed”.
- [x] `web/page/edge/page-steps.ts` -- dodaj `export async function holdPageClock(run: EdgeRun): Promise<number>`: `Emulation.setVirtualTimePolicy` z `{ policy: 'pause' }`, potem zwraca `pageClock(run)`. Komentarz (angielski, STE): od tej chwili zegar strony stoi do następnego `advancePageClock`; timer, który strona postawiła wcześniej, stoi przy swoim terminie. -- zatrzymany zegar daje górną granicę startu terminu.
- [x] `web/page/edge/netflix-browsing.edge.test.ts` -- import `SCREEN_CHECK_MS`, `UNRECOGNIZED_AFTER_MS` z `'../runtime/screen'` i `holdPageClock`. Helper suity login `startLogin(edit?)`: `start('login.html', loginUrl(), edit)`, `held = await holdPageClock(current)`, zwraca `{ current, held, afterTermMs: Math.ceil(held) + SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS + TERM_MARGIN_MS }`, `TERM_MARGIN_MS = 1_000` (ten sam zapas co dotąd: 11 000 − 10 000). Usuń `AFTER_TERM_MS`. `BEFORE_TERM_MS = 9_500` zostaje bezwzględne. 4 przypadki i nowy przypadek używają `startLogin` i `afterTermMs`; nowy przypadek dodatkowo `expect(held).toBeGreaterThanOrEqual(LATE_START_MS)`. Nowy komentarz zamiast linii 484–486: skąd granice (Design Notes). -- usuwa założenie „termin startuje przed 1 000 ms”.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `### DW-NEW-backlog-36-1: Przyczyna „cdp timeout: Page.navigate” w L3 na runnerze CI nie jest widoczna w logu bramki` (severity medium): podsumowanie przyczyny 2 z Design Notes, dowód (cytat z próby 2), miejsce (`web/page/edge/harness.ts:706`, `tools/cdp.mjs:302`, `.github/workflows/ci.yml`), propozycja: log vitest-edge jako artefakt CI i komunikat limitu `Page.navigate`, który nazywa etap (czy przyszło `Fetch.requestPaused` dokumentu, czy `Fetch.fulfillRequest` dostał odpowiedź). Ten sam placeholder w `deferred` frontmattera.

**Acceptance Criteria:**
- Given stary kod (cel 11 000 ms) i nowy przypadek z blokadą 1 500 ms, when V2 biegnie na ALDER, then przypadek jest czerwony na `no page message for the predicate in 15000 ms; got: hello` (asercja, nie kompilacja); given poprawka, when ta sama komenda, then jest zielony.
- Given poprawka, when 5 przypadków login i przypadek `watch-skip-intro.html` biegną po 5 razy bez obciążenia i po 5 razy z obciążeniem CPU (V3, V4), then każdy bieg jest zielony.
- Given diff ticketu, when przegląd, then asercje o produkcie i 4 nazwy przypadków są bez zmian, a `git diff 35b4ee52 -- .github tools web/page/runtime web/page/drivers` jest pusty.
- Given gałąź, when `npm run test:edge` i raz `tools/run-gates.ps1`, then oba zielone, `GATE PASS`, a `coverage-map` daje `check-netflix-screens#8` jako `covered`.

## Implementation Notes

Maszyna: ALDER (płyta `B760 Pro RS/D4`), Edge 159.0.4402.55, 2026-12-12. Baza `35b4ee52`. Commit zmiany: `feca4da1`.

- Pliki: `web/page/edge/page-steps.ts` (`holdPageClock`), `web/page/edge/netflix-browsing.edge.test.ts` (`start` z `edit`, `startLogin`, `afterTermMs` względem `held`, nowy przypadek „comes late”, usunięte `AFTER_TERM_MS`), `deferred-work.md` (DW-NEW-backlog-36-1).
- Dowód „przed” (kryterium 3), V2 na starym celu 11 000 ms: `%TEMP%\mediastation-briefs\backlog-36-dev-test-1.log`, komenda `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "comes late"`, exit 1, 1 czerwony: `L3 browsing: login.html > reports the screen error after the term also when the first screen check of the runtime comes late` z `Error: no page message for the predicate in 15000 ms; got: hello` (asercja, ten sam błąd co w CI).
- V1 (`npm run contracts`, `build:page`, `build:shell`): exit 0, 0 czerwonych (`backlog-36-dev-v1.log`).
- V2 po poprawce: `backlog-36-dev-test-2.log`, exit 0, 1 zielony; `npx tsc -p tsconfig.edge.json --noEmit` exit 0.
- V3/V4 bez obciążenia, 5 razy: `backlog-36-dev-test-3.log`, 10 biegów exit 0, 0 czerwonych (login 5 zielonych, watch 3 zielone w każdym).
- V3/V4 pod obciążeniem (20 procesów `while ($true) { }`, mutex `Local\MediaStation.Gate`): `backlog-36-dev-test-4.log`. 8 z 10 biegów exit 0. Czerwone: login bieg 3 (2 przypadki: „puts the ring on the continue button…” i „answers none to the arrows…”) i watch bieg 3 (1 przypadek: „moves the ring to the bar on down and back to the same prompt on Back”); wszystkie z `Edge cleanup failed: the Edge process <pid> did not exit` w `afterEach`, ciało przypadku zielone. To nie jest przyczyna 1 ani 2 (żadna asercja strony, żaden `no page message`, żaden `cdp timeout`); to już zapisany DW-484 (ten sam komunikat, ta sama lokalizacja harness.ts); bez nowego wpisu. Kryterium 2 w części „pod obciążeniem” nie jest w pełni spełnione z tego powodu: stan do decyzji Ticket Lead (Open).
- Decyzja (auto, 2026-12-12): nie zmieniam `exitTimeoutMs` ani `harness.ts` (plan: bez dłuższego czekania, `harness.ts` tylko do odczytu); przyczyna jest osobna i bez dowodu, że runner CI ma takie obciążenie.
## Plan Change Log

## Review Triage Log

### 2026-12-12 — Review pass
- verdicts: 14 findings — high 0, medium 0, low 3, false 6, maybe-false 0 (5 more rows are `reject` of `low` with no harm named or `carried` into patch rows below, see counts per row)
- findings:
  - `[low]` `[patch]` Blind 5 / Edge 2: no blank line before `### DW-NEW-backlog-36-2` and no newline at the file's end — patched: entry 2 removed (see the next row), the file now ends with a newline.
  - `[low]` `[patch]` Edge 1: DW-NEW-backlog-36-2 repeats the open DW-484 (same message, same `harness.ts` close) — patched: entry removed, the plan cites DW-484 under Implementation Notes, `deferred` holds only DW-NEW-backlog-36-1. Blind 6, 7 and 8 (temp-file evidence, missing control run, owner of entry 2) fall with it.
  - `[low]` `[patch]` Blind 8 (entry 1 `owner`) — `owner: backlog` is the value every entry of the file uses; no change.
  - `[false]` `[reject]` Blind 1 / Edge 3: `BEFORE_TERM_MS` is absolute, so `held` ≥ 9 500 asks for a moment that is gone — the plan's matrix row 3 states this case: `advancePageClock` throws `the page clock is at … ms, past 9500 ms`, a loud failure of the environment, not a silent pass.
  - `[false]` `[reject]` Blind 3 (margin and “at the latest”): `screen.ts:71-99` arms the deadline timer once, at the first check with no screen (`deadlineTimer` is not re-armed); `hello` goes before `watchScreens` (`runtime.ts:247-249`). The bound holds; the plan's Design Notes show it.
  - `[false]` `[reject]` Blind 4 / Edge 5: `holdPageClock` stands on its own evidence: the plan's probe showed `performance.now()` fixed (1 556,3 ms) 300 ms of wall later after `pause`; a second guard read adds code for a fact that the CDP policy gives.
  - `[low]` `[reject]` Blind 2: the late-start case checks “no screen” only at 9 500 ms, not just under the late term. Real but the old cases have the same check, a premature `error` is covered by the 9 500 ms probe in every case, and the guard would add a second target to the case.
  - `[low]` `[reject]` Blind 9 / Edge 4: no test of `edit` plumbing and the `<body` regexp: the single use is the late-start case, which fails if the script is not placed (`held` ≥ 1 500 is asserted); the fixture has one `<body`.
  - `[false]` `[reject]` Blind 3 sub-claim (test mirrors runtime constants): the import of `SCREEN_CHECK_MS` and `UNRECOGNIZED_AFTER_MS` is deliberate: the cases follow the runtime on a change of the term, as the plan says.
  - `[false]` `[reject]` Blind 7: control run of the old tests under load — no `harness.ts` code or virtual clock is in the `watch-skip-intro.html` case that also failed; DW-484 reports the same failure on an earlier build.
  - `[low]` `[reject]` Verification-gap lens: no findings.
  - `[low]` `[reject]` Intent-alignment lens: reading A (login fixed, `Page.navigate` deferred with DW-NEW-backlog-36-1) is the reading of ticket Notes; descriptive, no defect.
## Design Notes

**Przyczyna 1: `login.html` (kryterium 1).** Runtime stawia timer terminu 10 s przy pierwszym sprawdzeniu ekranu bez rozpoznania (`screen.ts:80-84`), a to sprawdzenie jest timerem 100 ms od startu runtime. Zegar strony (`performance.now()`) liczy od startu nawigacji, więc start terminu = czas nawigacji (z przechwyceniem `Fetch` przez harness) + start runtime + ≥ 100 ms + opóźnienie wątku strony. Test przesuwa zegar do stałych 11 000 ms, czyli zakłada start terminu ≤ 1 000 ms. Po budżecie zegar strony stoi, więc gdy termin startuje później, timer `error` nie biegnie nigdy, a 15 s zegara ściany w `waitMessage` nic nie zmienia: błąd jest deterministyczny.
- Dowód z CI (próba 1, krok „Run the gate”): `FAIL page/edge/netflix-browsing.edge.test.ts > L3 browsing: login.html > does not handle Back before the term and after it` / `Error: no page message for the predicate in 15000 ms; got: hello, backResult`. Strona po 11 000 ms nie wysłała żadnego `screen`. Te same 4 przypadki w obu próbach. Runner jest wolny: `FAIL npm-test-edge 337.2 s` (próba 1) i `379.7 s` (próba 2).
- Pomiar na ALDER (sonda, `%TEMP%\mediastation-briefs\backlog-36-plan-test-1.log`): `openFixture` 46–81 ms, zegar po `hello` 77,9–104,3 ms, timer pierwszego sprawdzenia postawiony przy 26–52 ms, `visibilityState` `visible`. Termin startuje przy ~130–150 ms, więc ALDER jest zielony.
- Wymuszenie na ALDER (`%TEMP%\mediastation-briefs\backlog-36-plan-test-2.log`): skrypt, który blokuje wątek strony 1 500 ms, przesuwa start terminu na 1 540,6 ms. Stary cel 11 000 ms: zegar 11 000,9 ms i `Error: no page message for the predicate in 15000 ms; got: hello` -- ten sam błąd co w CI. Zatrzymanie zegara po `hello` (1 556,3 ms; po 300 ms zegara ściany nadal 1 556,3 ms, więc `pause` zatrzymuje `performance.now()`) i cel 12 157 ms: `{"name":"error","root":true}`.
- Wersja Edge (158 kontra 159) nie jest potrzebna do wyjaśnienia; log jej nie wyklucza. Ryzyko resztkowe: gdy po merge bieg CI dalej pada na tych przypadkach z tym samym komunikatem, następny podejrzany to wirtualny czas Edge 158 (kryterium 7); nowy ticket otwiera Program Lead (opis ticketu).

**Dlaczego granice są poprawne (kryterium 2: powód zmiany budżetu).** Niech `held` = zegar strony zaraz po `holdPageClock`. Runtime wysłał `hello` przed `held`, a `schedule()` postawił timer 100 ms w tej samej chwili. Ten timer albo już pobiegł (przed `held`), albo stoi przy terminie ≤ `held + 100` i biegnie w wirtualnym czasie dokładnie wtedy. Start terminu ≤ `held + SCREEN_CHECK_MS`, więc `error` przychodzi przed `held + 100 + 10 000`. Cel `held + 100 + 10 000 + 1 000` mija go zawsze, niezależnie od szybkości maszyny; zapas 1 000 ms to ten sam zapas co dawne 11 000 − 10 000. Dolna granica: runtime nie startuje przed 0 ms, a pierwsze sprawdzenie najwcześniej po 100 ms, więc `error` nie przychodzi przed 10 100 ms i `BEFORE_TERM_MS = 9 500` zostaje ważne. Budżet to czas wirtualny: przypadek nie czeka dłużej na zegarze ściany.

**Przyczyna 2: `cdp timeout: Page.navigate` (kryterium 1, osobno).** Inna przyczyna niż 1: plik `netflix-watch.edge.test.ts` nie używa wirtualnego zegara, a każdy przypadek ma swój Edge i profil, więc stan przypadków login nie przechodzi. Dowód z CI (próba 2): `FAIL page/edge/netflix-watch.edge.test.ts > L3 watch: watch-skip-intro.html > puts the ring on the prompt with no key, says none on up and clicks the prompt once on OK` / `Error: cdp timeout: Page.navigate` / `❯ Timeout._onTimeout ../tools/cdp.mjs:302:45`. Edge nowego procesu nie odpowiedział na pierwsze `Page.navigate` (z `about:blank` na adres fixture, z przechwyceniem `Fetch`) w `callLimit` = 15 000 ms zegara ściany. Na ALDER cały `openFixture` trwa 46–81 ms. To 1 z ok. 222 nawigacji w dwóch próbach. Log bramki ma tylko podsumowanie, a CI nie zapisuje logu vitest-edge jako artefaktu (`gh api .../runs/48968758560/artifacts`: pusto), więc etap (brak `Fetch.requestPaused`, późny `Fetch.fulfillRequest`, późny commit) nie jest widoczny. Na ALDER nie da się go odtworzyć.

**Decyzje (2026-12-12 (auto)):**
- Przyczyna 1: poprawka w teście L3 (zatrzymanie zegara po `hello` i cel względny), nie w runtime: zachowanie produktu (termin 10 s od pierwszego sprawdzenia) jest poprawne, a błędne było założenie testu. Nie przypinamy Edge w CI (kryterium 7 nie zachodzi: przyczyna jest w kodzie testu).
- Przyczyna 2: bez zmiany kodu w tym tickecie. Dłuższy limit `Page.navigate` byłby dłuższym czekaniem bez przyczyny, a ponawianie jest zabronione. Wpis `DW-NEW-backlog-36-1` i follow-up pod Open: nowy ticket (artefakt logu vitest-edge w CI i komunikat limitu z nazwą etapu). Zakres tych zmian to `.github/workflows/*` i harness, a ticket jest pilny (notatka ticketu: druga, osobna przyczyna idzie pod Open).
- Odpowiedź na pytanie z Notes ticketu: czerwień `login.html` nie zależy od limitów 15 000 ms (zegar strony stoi, żaden limit zegara ściany nie pomaga); limit `Page.navigate` 15 000 ms jest ok. 200 razy dłuższy niż `openFixture` na ALDER, a pomiaru czasu nawigacji na runnerze brak, więc jego zmiana nie ma podstawy.
- Kryterium 3 dla przyczyny 2: stanu „przed” nie da się odtworzyć (brak etapu w logu, brak Edge 158). Dowód zastępczy: przypadek `watch-skip-intro.html` 5 razy zielony bez obciążenia i 5 razy pod obciążeniem CPU na ALDER (V4).
- Obciążenie CPU (V3, V4) trzyma mutex bramki `Local\MediaStation.Gate` przez cały bieg (brief Ticket Lead: inaczej bramki epiki 6 obok dostają fałszywy limit).

## Verification

Maszyna: ALDER. Każdy pełny bieg testów: cały wynik do `%TEMP%\mediastation-briefs\backlog-36-dev-test-<k>.log` (`<k>` liczy biegi); ścieżka, komenda, kod wyjścia, commit i każdy czerwony test idą do Implementation Notes.

**Commands:**
- V1 (w `web/`): `npm ci` (gdy brak `node_modules`), `npm run contracts`, `npm run build:page`, `npm run build:shell` -- expected: każdy exit 0 (`build:shell` robi też `typecheck`, w tym `tsconfig.edge.json`).
- V2 (w `web/`): `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "comes late"` -- expected: na starym kodzie (pierwsze zadanie) exit 1, czerwony na `no page message for the predicate in 15000 ms; got: hello`; po poprawce exit 0.
- V3 (w `web/`): `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "login.html"` 5 razy, potem 5 razy pod obciążeniem -- expected: 5 przypadków zielonych w każdym biegu.
- V4 (w `web/`): `npx vitest run --config vitest.edge.config.ts page/edge/netflix-watch.edge.test.ts -t "watch-skip-intro.html"` 5 razy, potem 5 razy pod obciążeniem -- expected: zielone w każdym biegu.
- Obciążenie dla V3 i V4: skrypt w `%TEMP%` (poza repo), który bierze mutex `Local\MediaStation.Gate` (`[System.Threading.Mutex]::new($false, 'Local\MediaStation.Gate')`, `WaitOne()`), startuje N = 20 (rdzenie logiczne ALDER) procesów `pwsh -NoProfile -Command "while ($true) { }"`, biegnie V3 i V4 po 5 razy, zatrzymuje procesy w `finally` i zwalnia mutex -- expected: procesy zatrzymane, mutex zwolniony.
- V5 (w `web/`): `npm run test:edge` raz -- expected: exit 0, 0 czerwonych.
- V6 (w katalogu głównym): `git diff 35b4ee526fd77659590cdd5a2db1308db819dc57 --stat -- .github tools web/page/runtime web/page/drivers` -- expected: pusty wynik (kryteria 4 i 6).
- V7 (w katalogu głównym): `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-36` raz, w tle, limit ≥ 45 min, czekać do `GATE PASS` lub `GATE FAIL` -- expected: `GATE PASS`, `npm-test-edge` PASS, `coverage-map` PASS z `check-netflix-screens#8` jako `covered`.
- `dotnet test --filter "Category!=Desktop"`: nie dotyczy, diff nie dotyka .NET (bramka V7 i tak go uruchamia).

**Live (not-applicable: live checks off):**
- Bieg CI na runnerze po pushu `origin/master` (Program Lead po merge; nie jest kryterium ticketu): `not-applicable`, powód `live checks off` i poza zakresem ticketu.
- Edge z oknem, aplikacja, konto Netflix: `not-applicable`, powód `live checks off`.

**Manual checks (if no CLI):**
- W diffie `netflix-browsing.edge.test.ts`: każdy `expect` 4 starych przypadków jest ten sam co na `35b4ee52`; zmienia się tylko wywołanie startu i cel zegara.

## Auto Run Result

Dev stage (2026-12-12, ALDER, board `B760 Pro RS/D4`, Edge 159.0.4402.55). Final status `built`; `followup_review_recommended: false` (0 patched entries of `high`, 0 of `medium`; 3 patched `low`, all in the DW file).

**Zmiana.** Przyczyna 1 (`login.html`): test przesuwał zegar strony do stałych 11 000 ms, a termin 10 s startuje przy pierwszym sprawdzeniu ekranu, które na wolnej maszynie przychodzi po 1 000 ms zegara strony. Teraz `holdPageClock` zatrzymuje zegar po `hello`, a cel to `held + SCREEN_CHECK_MS + UNRECOGNIZED_AFTER_MS + 1 000`. Przyczyna 2 (`cdp timeout: Page.navigate`) nie ma dowodu w logu i nie da się jej odtworzyć: wpis DW-NEW-backlog-36-1, bez zmiany kodu.

**Pliki.**
- `web/page/edge/page-steps.ts` — nowa `holdPageClock`.
- `web/page/edge/netflix-browsing.edge.test.ts` — `start` z `edit`, `startLogin`, cel względem `held`, nowy przypadek „comes late” (strona blokuje wątek 1,5 s), usunięte `AFTER_TERM_MS`; 4 nazwy i asercje o produkcie bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — DW-NEW-backlog-36-1.
- Ten plan.

**Commity.** `feca4da1` (kod i DW-1), `4c9b4ea6` (notatki planu), `4d78bc9e` (triage review, usunięty zdublowany wpis).

**Review (thorough, 4 soczewki).** 14 ustaleń; 3 patche `low` (wpis DW powtarzający DW-484 usunięty, format pliku DW), reszta odrzucona z uzasadnieniem w Review Triage Log. Odroczone: DW-NEW-backlog-36-1 (medium).

**Residual risks.**
- Pod obciążeniem 20 procesów CPU 2 z 10 biegów V3/V4 padły na `Edge cleanup failed: the Edge process <pid> did not exit` (w `afterEach`, ciało przypadku zielone); to istniejący DW-484, nie przyczyna 1 ani 2. Kryterium 2 „zielone w każdym biegu pod obciążeniem” nie jest więc w pełni spełnione; decyzja do Ticket Lead.
- Przyczyna 2 (`Page.navigate`) zostaje nienaprawiona i niewidoczna w logu CI (DW-NEW-backlog-36-1).
- Dowód na runnerze: bieg CI po merge (Program Lead).

## Verification record (dev stage, ALDER)

Wszystkie punkty żywe: `not-applicable`, powód `live checks off`.

| Komenda | Commit | Exit | Wynik |
|---|---|---|---|
| V1 `npm run contracts`, `build:page`, `build:shell` (`backlog-36-dev-v1.log`) | `35b4ee52` + zmiana testu | 0, 0, 0 | zielone |
| V2 przed poprawką: `npx vitest run --config vitest.edge.config.ts page/edge/netflix-browsing.edge.test.ts -t "comes late"` (`backlog-36-dev-test-1.log`) | pracujące drzewo na starym celu | 1 | 1 czerwony: `L3 browsing: login.html > reports the screen error after the term also when the first screen check of the runtime comes late`, `no page message for the predicate in 15000 ms; got: hello` |
| V2 po poprawce, ta sama komenda (`backlog-36-dev-test-2.log`); `npx tsc -p tsconfig.edge.json --noEmit` | pracujące drzewo, potem `feca4da1` | 0; 0 | 1 zielony; tsc czysty |
| V3 i V4 bez obciążenia, 5 razy każdy (`backlog-36-dev-test-3.log`) | `feca4da1` | 0 ×10 | login 5 zielonych, watch 3 zielone, w każdym biegu |
| V3 i V4 pod obciążeniem 20 procesów, mutex `Local\MediaStation.Gate` (`backlog-36-dev-test-4.log`) | `feca4da1` | 0 ×8, 1 ×2 | czerwone: login bieg 3 (2 przypadki: „puts the ring on the continue button after the term…”, „answers none to the arrows…”) i watch bieg 3 („moves the ring to the bar on down and back to the same prompt on Back”), wszystkie `Edge cleanup failed … did not exit` = DW-484 |
| V5 `npm run test:edge` | `4d78bc9e` | 0 | jako krok `npm-test-edge` bramki (144,0 s), 0 czerwonych |
| V6 `git diff 35b4ee52 --stat -- .github tools web/page/runtime web/page/drivers` | `4d78bc9e` | 0 | pusty |
| V7 `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-36` (`backlog-36-dev-gate.log`) | `4d78bc9e` | 0 | `GATE PASS`; `npm-test-edge` PASS, `coverage-map` PASS (`MAP covered=33 live-only=252 gap=0`), `dotnet-test` PASS |
| `dotnet test --filter "Category!=Desktop"` | — | — | w bramce (`dotnet-test` PASS); diff nie dotyka .NET |