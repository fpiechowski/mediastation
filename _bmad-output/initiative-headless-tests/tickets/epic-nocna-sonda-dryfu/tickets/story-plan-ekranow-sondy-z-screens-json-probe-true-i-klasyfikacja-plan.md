---
title: 'Plan ekranów sondy z screens.json (probe: true) i klasyfikacja strony: ok, limit, konto w użyciu, brak sesji'
type: feature
ticket: '4'
created: '2026-12-22'
status: built
baseline_revision: '3e23ab4e892aae90aab079176e7b26968bf700f8'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-7.4-1: classifyPage daje ok dla bramy profili na każdym kroku sondy, więc zła strona kroku search albo title może wyglądać na zdrową.
    evidence: |-
      Brama profili to strona członka (reguły 2 i 5, wiersz R6-C1). Kolejność kroków z screens.json stawia /ProfilesGate przed /search i /title/<id>. Trzy soczewki zgłosiły to samo; sygnatura classifyPage({ url, html }) jest ustalona planem 7.4. Naprawa w 7.5, które zna oczekiwany ekran kroku.
    location: >-
      tools/drift-probe-screens.mjs (classifyPage)
    severity: medium
  - summary: >-
      DW-NEW-7.4-2: wylogowana sesja przekierowana na stronę startową daje other, nie no-session.
    evidence: |-
      no-session wymaga ścieżki /login albo pola field-userLoginId. Wylogowane wejście na /browse może trafić na stronę startową z innym polem e-mail, wtedy classifyPage daje other, a ocena robi z tego error. Repo nie ma zrzutu tej strony. Naprawa w 7.5 po pierwszym żywym biegu.
    location: >-
      tools/drift-probe-screens.mjs (classifyPage, LOGIN_PATH, LOGIN_FIELD_UIA)
    severity: medium
---

<intent-contract>

## Intent

**Traces:** R6, R4

**Problem:** Sonda dryfu (AD-23) nie ma jeszcze listy ekranów do przechwycenia ani reguły, która mówi, czy przechwycona strona to zdrowy ekran, `limit`, „konto w użyciu”, brak sesji czy strona nieznana. Bez tego przechwytywanie (7.5) nie wie, dokąd iść, a klient `account-read` nie ma listy `allowedPaths`.

**Approach:** Nowy moduł Node z czystymi funkcjami, bez Edge i bez konta: plan kroków z wpisów `probe: true` pliku `screens.json` (trasa adresem dla każdego ekranu, `allowedPaths` z planu, odmowa `/watch`) oraz `classifyPage({ url, html })` na tekście i znacznikach HTML. Testy `node --test` na fixture'ach repo i na jednym fixture'ze syntetycznym.

## Boundaries & Constraints

**Always:**
- C1, AD-23 „Zakres”: plan ma tylko ekrany przeglądania z `probe: true`; żaden krok i żadna pozycja `allowedPaths` nie zaczyna się od `/watch`; wpis `screen: watch` z `probe: true` daje błąd (wyjątek), a nie cichy pominięty krok.
- Trasa to adres (`account-read` nie wysyła `Input.*`, wpis 7.2): żadna trasa nie wymaga kliknięcia ani wpisania tekstu. Parametr `q` wyszukiwania to stała w kodzie.
- Kolejność kroków = kolejność wpisów w pliku.
- Każdy adres z `resolveStepUrl` przechodzi `accountReadAllows(url, { origin, allowedPaths })` z `tools/cdp.mjs` z `allowedPaths` tego samego planu.
- Powód klasyfikacji to słowo z listy powodów AD-22: `limit` albo `no-session` (albo `null` dla `ok` i `other`). „Konto w użyciu” ma powód `limit`.
- `LIMIT_PATTERN` jest importowany z `tools/netflix-probe-common.mjs`, nie kopiowany.
- Moduł nie pisze plików, nie startuje procesów i nie czyta sieci. Testy nie zmieniają plików w repo (kopie `screens.json` w katalogu tymczasowym).

**Never:**
- Przechwytywanie stron, start Edge, klient CDP, oczekiwanie na stronę: to wpis 7.5.
- Ocena offline (sanitizer, L3, `KEPT_UIA`): to wpis 7.1. Wynik `could-not-run`, `error` i raport: wpisy 7.5, 7.6, 7.7.
- Powód `no-profile`: to wpis 7.5.
- Zmiana `screens.json`, fixture'ów w `web/page/drivers/netflix/fixtures/`, `tools/cdp.mjs`, `tools/netflix-probe-common.mjs` albo `driver.ts`.
- Biblioteka DOM (jsdom, linkedom) w `tools/`: klasyfikacja działa na tekście HTML, jak `web/scripts/sanitize-fixture.mjs`.
- Żywy check, aplikacja, Edge z oknem, konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R4-P1 | Plan z `screens.json` repo | `web/page/drivers/netflix/fixtures/screens.json` | kroki `browse`, `modal`, `profiles`, `search`, `title` w tej kolejności; `dropped` pusty; `allowedPaths` = `['/browse', '/ProfilesGate', '/search', '/title/*']` | brak błędu |
| R4-P2 | Tylko `probe: true` | kopia z `probe: false` dla `search` i z `probe: true` dla `browse-progress-row.html` | `search` nie ma w krokach; `browse-progress-row.html` jest krokiem `browse` na swoim miejscu w pliku | brak błędu |
| R4-P3 | `watch` z `probe: true` (ujemny) | kopia, w której `watch.html` ma `probe: true` | — | wyjątek z `watch` w treści |
| R4-P4 | Trasa `/watch` (ujemny) | `routes` z trasą `browse` = `/watch/1` | — | wyjątek z `/watch` w treści |
| R4-P5 | Ekran bez trasy adresem | kopia z `error.html` z `probe: true` | `error` w `dropped` z powodem `no-address-route`; nie ma go w krokach ani w `allowedPaths` | brak błędu |
| R4-P6 | Adres kroku z karty | krok `title` i `modal`, HTML `browse.html` | `https://www.netflix.com/title/1`, `https://www.netflix.com/browse?jbv=1`; każdy adres przechodzi `accountReadAllows`; `https://www.netflix.com/watch/1` nie przechodzi | brak karty z `jbv` daje wyjątek |
| R6-C1 | Zdrowe ekrany | `browse.html`, `modal.html`, `profiles.html`, `search.html`, `title.html` z ich trasą | `{ page: 'ok', reason: null }` | — |
| R6-C2 | Limit | `limit.html`, url `/watch/1` | `{ page: 'limit', reason: 'limit' }` | — |
| R6-C3 | Brak sesji | `login.html`, url `/login` | `{ page: 'no-session', reason: 'no-session' }` | — |
| R6-C4 | Konto w użyciu | `tools/fixtures/drift-probe-account-in-use.synthetic.html` | `{ page: 'account-in-use', reason: 'limit' }` | — |
| R6-C5 | Strona nieznana | HTML bez `nav-home`, bramy, pola logowania i tekstu limitu | `{ page: 'other', reason: null }` | ocena (7.1/7.7) daje `error` |
| R6-C6 | Limit bez tekstu (ujemny) | `limit.html` z pustym `<h1>` | `page` ≠ `limit` (`other`) | — |
| R6-C7 | Tekst limitu na stronie członka (ujemny) | `browse.html` z tekstem „Zbyt wiele osób” w treści karty | `{ page: 'ok' }` | — |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/fixtures/screens.json` -- wejście planu: tablica `{ file, screen, probe }`; dziś `probe: true` mają `browse.html`, `modal.html`, `profiles.html`, `search.html`, `title.html` (w tej kolejności). Tylko do odczytu.
- `web/page/drivers/netflix/driver.ts:50` -- `PROFILES_GATE_PATH = '/ProfilesGate'`: trasa bramy profili, której driver używa (`:652`, AD-6 „Zmiana profilu”). Tylko do odczytu.
- `web/page/drivers/netflix/driver.ts:64-76` -- znaczniki, które klasyfikacja powtarza: `ERROR` (`.error-page, .nfp-fatal-error-view, .watch-video--error-view`), `GATE` (`profile-gate-screen`, `profile-selector`), `MEMBER_PAGE` (`a[data-uia="nav-home"]`), `LANGUAGE_PREFIX`. `recognizeScreen` (`:555-573`) czyta tekst limitu tylko w elemencie błędu albo na `/watch` bez `video`.
- `web/page/drivers/netflix/fixtures/*.html` -- karty mają `href="/browse?jbv=<n>"` (`progress-card`, `standard-card`); `limit.html` ma `<h1>Zbyt wiele osób korzysta teraz z Twojego konta.</h1>` w `.error-page`; `login.html` ma `data-uia="field-userLoginId"`; `profiles.html` ma bramę i `nav` bez `nav-home`.
- `web/page/drivers/netflix/fixture-guard.test.ts:287` -- `/search?q=1` jest adresem „w normie” fixture'ów; stąd stała `q`.
- `tools/netflix-probe-common.mjs:21` -- `export const LIMIT_PATTERN` (import). Moduł przy imporcie liczy tylko ścieżki; import jest bezpieczny w teście (robi to `netflix-probe-common.test.mjs`).
- `tools/cdp.mjs:74-87` -- `accountReadAllows(url, { origin, allowedPaths })`: wpis z `/*` bierze ścieżki pod nim; zapytanie się nie liczy. Test planu go używa.
- `tools/cdp.d.mts` -- wzór pliku `.d.mts` (komentarz nagłówka, `export function` z typami).
- `tools/netflix-probe-common.test.mjs:1-11` -- wzór testu: nagłówek z poleceniem `node --test`, `node:test`, `node:assert/strict`.
- `web/scripts/sanitize-fixture.mjs` -- wzór pracy na tekście HTML bez biblioteki DOM.
- `tools/run-gates.ps1` -- krok `selftests` biegnie `node --test` na `tools/*.test.mjs`, więc nowy test wchodzi do bramki sam.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe-screens.mjs` -- nowy moduł: `SCREENS_JSON` (ścieżka repo), `ROUTES` (tabela niżej), `SEARCH_QUERY = '1'`, `ACCOUNT_IN_USE_PATTERN`, `buildProbePlan(entries, { routes } = {})`, `loadProbePlan(path = SCREENS_JSON)`, `cardIdFromBrowse(html)`, `resolveStepUrl(step, { origin, browseHtml })`, `pageText(html)`, `classifyPage({ url, html })` -- czyste funkcje dla 7.5 i 7.7; zasady w Design Notes.
- [x] `tools/drift-probe-screens.d.mts` -- typy eksportów, jak `tools/cdp.d.mts` -- moduł `.mjs` jest importowany z TypeScript (jak `cdp.mjs` w `web/page/edge/harness.ts`).
- [x] `tools/fixtures/drift-probe-account-in-use.synthetic.html` -- minimalna strona syntetyczna (komentarz nagłówka: syntetyczna, bez zrzutu, data) z tekstem „Twoje konto jest używane na innym urządzeniu.” w `.error-page`, bez `nav-home` -- brak fixture'u „konto w użyciu” w repo.
- [x] `tools/drift-probe-screens.test.mjs` -- testy wierszy macierzy R4-P1…R4-P6 i R6-C1…R6-C7; kopie `screens.json` i zmienione HTML tylko w `mkdtempSync` i w pamięci -- verify (1) i (2) ticketu, przypadki ujemne epiki.
- [x] `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/tickets/story-plan-ekranow-sondy-z-screens-json-probe-true-i-klasyfikacja-plan.md` -- w `## Implementation Notes` zapisać wynik `loadProbePlan()` na repo (kroki, `dropped`, `allowedPaths`) i potwierdzić tabelę tras z Design Notes -- verify (3).

**Acceptance Criteria:**
- R4: WHEN `loadProbePlan()` czyta `screens.json` repo, the module shall zwrócić 5 kroków w kolejności pliku, pusty `dropped` i `allowedPaths` bez pozycji zaczynającej się od `/watch`.
- R4: IF kopia `screens.json` ma wpis `screen: watch` z `probe: true`, THEN `loadProbePlan` shall rzucić błąd z nazwą `watch`.
- R4: WHEN `resolveStepUrl` daje adres kroku, the address shall przejść `accountReadAllows` z `allowedPaths` tego planu, a `https://www.netflix.com/watch/1` shall nie przejść.
- R6: WHEN `classifyPage` dostaje `limit.html` albo fixture syntetyczny „konto w użyciu”, the result shall mieć `reason: 'limit'`; WHEN dostaje `login.html`, the result shall mieć `reason: 'no-session'`.
- R6: IF `limit.html` nie ma tekstu limitu, THEN `classifyPage` shall nie dać `page: 'limit'`.
- Wspólny `verify` epiki: WHEN bramka biegnie na gałęzi, it shall skończyć się `GATE PASS` z `MAP ... gap=<n>` bez wzrostu `gap`, a krok `selftests` shall wykazać testy z `tools/drift-probe-screens.test.mjs`; `git status` po testach shall być czysty poza plikami tego ticketu.

## Implementation Notes

Etap dev (`bmad-build-auto`, route `full`, w tej sesji bez podagenta), ran on ALDER (board `B760 Pro RS/D4`), HEAD `01dbdd2e66fcdc9ee1029f2171cca13f0e224fba`.

**Pliki:** `tools/drift-probe-screens.mjs` (moduł), `tools/drift-probe-screens.d.mts` (typy), `tools/fixtures/drift-probe-account-in-use.synthetic.html` (fixture syntetyczny), `tools/drift-probe-screens.test.mjs` (23 testy po review pass dev: R4-P1…R4-P6, R6-C1…R6-C7 i przypadki brzegowe; 27 po niezależnym review, zob. `## Independent review`).

**Wynik `loadProbePlan()` na repo** (potwierdza tabelę tras z Design Notes: żaden ekran `probe: true` nie wypada):

- `steps`: `browse` (`browse.html`, `/browse`), `modal` (`modal.html`, `/browse?jbv={id}`, `needsCard`), `profiles` (`profiles.html`, `/ProfilesGate`), `search` (`search.html`, `/search?q=1`), `title` (`title.html`, `/title/{id}`, `needsCard`).
- `dropped`: `[]`.
- `allowedPaths`: `['/browse', '/ProfilesGate', '/search', '/title/*']`.

**Decyzje i odchylenia:**
- `needsCard` pojawia się w kroku tylko dla tras z `{id}`; pozostałe kroki mają trzy pola. Test R4-P1 porównuje całą tablicę.
- Plan z samych wpisów (`buildProbePlan`) i z pliku (`loadProbePlan`) jest ten sam: osobny test to pilnuje.
- Wpis `watch` z `probe: true` rzuca wyjątek także dla innych plików `watch-*.html`, bo reguła patrzy na pole `screen`.
- Strona członka w `classifyPage` to znacznik `a[data-uia="nav-home"]` (tag `<a>`, nie dowolny element) albo brama; tak jak `MEMBER_PAGE` i `GATE` w `driver.ts`.
- `ACCOUNT_IN_USE_PATTERN` ma tylko fixture syntetyczny (`tools/fixtures/drift-probe-account-in-use.synthetic.html`): pierwszy żywy bieg sprawdza prawdziwy komunikat „konto w użyciu” (polski i angielski); pozycja na liście Live niżej.
- Wszystkie testy przeszły za pierwszym razem; `tsc --noEmit --strict tools/drift-probe-screens.d.mts` kończy się kodem 0.

**Ryzyko dla 7.5** (nie zmienia tego planu): kolejność z pliku stawia `/ProfilesGate` przed `/search` i `/title/<id>`. Gdy żywa brama zostaje po wejściu na `/ProfilesGate`, następne strony mogą pokazać bramę (`classifyPage` da im `ok`, bo brama to strona członka). `tickets.py note` odmówił (`store is nimbalyst`), a narzędzia trackera nie działają w worktree (AGENTS.md), więc linia dla wpisu 5 idzie pod `Open` w handoffie dla Ticket Leada.

## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 30 findings — high 0, medium 9, low 15, false 3, maybe-false 3
- findings:
  - Blind Hunter (11):
    - `[false]` `[reject]` Plan ma `status: in-progress` i blok `ready-for-dev` — to stan w trakcie dev; Finalize ustawia `built` i zastępuje blok.
    - `[false]` `[reject]` Brak dowodu bramki w Implementation Notes — bramka biegnie po review, a wynik trafia do `## Verification` przy Finalize.
    - `[medium]` `[defer]` Brama profili daje `ok` na każdym kroku i maskuje dryf — DW-NEW-7.4-1; wiersz R6-C1 i sygnatura są z planu, naprawa w 7.5 (grupa z Edge 6 i Intent 4).
    - `[medium]` `[patch]` Znaczniki (`nav-home`, klasa błędu, pole logowania) szukane w surowym HTML, razem z komentarzami i skryptami — `classifyPage` czyści teraz komentarze, `script`, `style`, `noscript` przed szukaniem znaczników; test „a marker inside a comment, a script or a style” (grupa z Edge 1 i Intent 2).
    - `[low]` `[patch]` `pageText` kończy tag na pierwszym `>` także w wartości atrybutu — ten sam wzorzec tagu co w `ANCHOR`; test `aria-label="a > b"` (grupa z Edge 3).
    - `[low]` `[reject]` Test polskiego komunikatu jest kołowy (wzorzec i fixture tego samego autora) — znane i opisane (fixture `.synthetic`, lista Live w Verification); `in use on another` w osobnym wzorcu jest celowe (sprawdzany przed `LIMIT_PATTERN`).
    - `[low]` `[patch]` Przypadek „adres, którego `URL` nie parsuje” używał `not a url`, a to jest ścieżka względna — test używa `https://` i sprawdza, że `new URL` rzuca.
    - `[low]` `[reject]` Wiele kroków `browse` a jedno `browseHtml` — z założenia: 7.5 podaje stronę ostatnio przechwyconego `/browse`; R4-P2 wymaga kroków w kolejności pliku.
    - `[low]` `[reject]` Testy zależą od nazw plików i tekstów fixture'ów — każda zmiana jest chwytana przez `notEqual`; poprawka byłaby większa niż zysk.
    - `[low]` `[reject]` `isWatchPath` nie zna `//watch` ani kodowania procentowego — `ROUTES` to stała kodu, szew `routes` jest tylko dla testów.
    - `[low]` `[reject]` Brak nazwy pliku w błędzie JSON, `classifyPage` bez sprawdzenia origin, opcjonalny drugi parametr w `.d.mts` — nie wpływa na wynik; plik wejściowy to `screens.json` repo.
  - Edge Case Hunter (9):
    - `[medium]` `[patch]` `hasErrorMarker` i `hasUia` na surowym HTML — jak Blind 4.
    - `[low]` `[reject]` Przy znaczniku błędu na stronie członka tekst limitu liczy się z całej strony — tak ustala reguła 3 planu; czytanie samego elementu błędu wymaga wyciągania elementu z tekstu HTML.
    - `[low]` `[patch]` Wzorzec tagu w `pageText` — jak Blind 5.
    - `[medium]` `[patch]` `cardIdFromBrowse` pomija `&amp;jbv=` (zrzut DOM zamienia `&` w atrybucie) i bierze `jbv=12abc` — wzorzec `(?:[?&]|&amp;)jbv=(\d+)(?!\w)`; dwa przypadki w teście.
    - `[low]` `[reject]` `resolveStepUrl` z origin ze `/` na końcu albo z ręcznie zbudowanym krokiem — kroki pochodzą z `buildProbePlan`, origin z `BASE`.
    - `[medium]` `[defer]` `classifyPage` bez oczekiwanego ekranu — DW-NEW-7.4-1.
    - `[low]` `[patch]` Wariant `inLabel` bez `notEqual` — `notEqual` dodany.
    - `[false]` `[reject]` Twierdzenie „każdy adres z `resolveStepUrl` przechodzi `accountReadAllows`” nie jest wywołaniem — to własność planu, nie wywołanie; test R4-P6 sprawdza ją dla każdego kroku planu repo.
    - `[low]` `[reject]` Reguła limitu różni się od `recognizeScreen` — plan (Design Notes, reguła 3) ustala to wprost: tekst całej strony poza stroną członka.
  - Verification Gap Reviewer (3):
    - `[medium]` `[patch]` Strona członka z znacznikiem błędu i bez tekstu limitu (wynik `other`) bez testu — test „a member page with an error marker and no limit text is other”, dla trzech klas znacznika.
    - `[low]` `[patch]` Trzy klasy znacznika błędu: test tylko dla `error-page` — ten sam test obejmuje wszystkie trzy.
    - `[low]` `[patch]` Znacznik członka to tag `<a>`, bez testu — test „the member marker is the link nav-home”.
  - Intent Alignment Auditor (6):
    - `[medium]` `[patch]` R6-C7 sprawdzony tylko w atrybutach, bo `browse.html` nie ma węzłów tekstowych — test dodaje widoczny tekst z limitem do `browse.html` i do bramy.
    - `[medium]` `[patch]` Znaczniki na surowym HTML, tekst na oczyszczonym — jak Blind 4.
    - `[low]` `[reject]` Reguła limitu luźniejsza niż w `driver.ts` — jak Edge 9.
    - `[medium]` `[defer]` `ok` to test znacznika, nie ekranu kroku — DW-NEW-7.4-1.
    - `[maybe-false]` `[reject]` Kryteria bramki (`GATE PASS`, `MAP gap`, wiersze selftests) poza diffem — rozstrzyga bieg bramki po tym review; zapis w `## Verification` (ta pozycja jest `low` po ewentualnym czerwonym kroku, więc nie jest odroczona).
    - `[maybe-false]` `[reject]` `ACCOUNT_IN_USE_PATTERN` szerszy niż potrzeba i sprawdzany tylko na fixture'ach — decyzja planu (auto) z 2026-12-22; prawdziwy tekst sprawdza pierwszy żywy bieg (lista Live); gdyby tylko `low`, odrzucone.
    - `[maybe-false]` `[reject]` Ekran `watch` rozpoznany po polu `screen` — ekran o innej nazwie z `probe: true` bez trasy idzie do `dropped`, a trasa `/watch` rzuca wyjątek; oba przypadki mają testy.

## Design Notes

**Tabela „ekran → trasa albo wypada, powód”** (verify (3); źródło: `screens.json`, fixture'y, `driver.ts`). Żaden ekran `probe: true` nie wypada: do każdego da się dojść samym adresem. Decyzja (2026-12-22 (auto)): wpisu w Notes epiki nie ma, bo lista ekranów się nie zmienia.

| Ekran (`probe: true`) | Trasa | Źródło trasy |
|---|---|---|
| `browse` | `/browse` | `BROWSE_PATH`, `driver.ts:74`; `openBrowse`, `netflix-probe-common.mjs:324` |
| `modal` | `/browse?jbv=<id>` | `href` kart w `browse.html` i `modal.html` |
| `profiles` | `/ProfilesGate` | `PROFILES_GATE_PATH`, `driver.ts:50` |
| `search` | `/search?q=1` | `SEARCH_PATH`, `driver.ts:73`; norma `fixture-guard.test.ts:287` |
| `title` | `/title/<id>` | `TITLE_PATH`, `driver.ts:72` |

`<id>` to `jbv` pierwszej karty `a[data-uia$="-card"]` z `href` `…jbv=<cyfry>` w HTML przechwyconej strony `/browse`, w kolejności dokumentu (w `browse.html`: `1`). Krok `modal` i `title` przed krokiem `browse` w pliku daje wyjątek: nie ma strony, z której wziąć `<id>`.

**Kształt (wzór):**

```js
const plan = loadProbePlan();
// { steps: [{ screen: 'browse', file: 'browse.html', path: '/browse' },
//           { screen: 'modal', file: 'modal.html', path: '/browse?jbv={id}', needsCard: true }, ...],
//   dropped: [], allowedPaths: ['/browse', '/ProfilesGate', '/search', '/title/*'] }
resolveStepUrl(plan.steps[1], { origin: 'https://www.netflix.com', browseHtml }); // 'https://www.netflix.com/browse?jbv=1'
classifyPage({ url: 'https://www.netflix.com/login', html: loginHtml });         // { page: 'no-session', reason: 'no-session' }
```

`allowedPaths` to ścieżki kroków bez zapytania, bez powtórzeń, w kolejności kroków; `/title/{id}` daje `/title/*`. Ekran z `probe: true` bez wpisu w `ROUTES` (np. `error`) idzie do `dropped` z `reason: 'no-address-route'`. Szew `routes` w `buildProbePlan` jest tylko dla przypadku ujemnego R4-P4; każda trasa (z `ROUTES` i z szwu) zaczynająca się od `/watch` (po zdjęciu prefiksu języka) daje wyjątek.

**Klasyfikacja** (kolejność reguł; pierwsza trafiona wygrywa):
1. `text` = `pageText(html)`: bez komentarzy, `script`, `style`, `noscript` i znaczników, z podstawowymi encjami, białe znaki zwinięte.
2. Strona członka = `data-uia="nav-home"` albo brama (`profile-gate-screen`, `profile-selector`). Znacznik błędu = klasa `error-page`, `nfp-fatal-error-view` albo `watch-video--error-view`.
3. Tekst wzorców limitu liczy się tylko, gdy jest znacznik błędu albo strona nie jest stroną członka (jak `recognizeScreen`: tytuł z takim zdaniem na `/browse` nie daje `limit`). Wtedy `ACCOUNT_IN_USE_PATTERN` → `account-in-use`, potem `LIMIT_PATTERN` → `limit`.
4. Ścieżka `/login` (po prefiksie języka) albo `data-uia="field-userLoginId"` → `no-session`.
5. Znacznik błędu → `other`. Strona członka → `ok`. Reszta → `other`.

Zmiana kolejności (2026-12-22 (auto), niezależne review): reguła 4 bez znacznika błędu idzie przed regułą 3. Tekst planów na stronie wylogowanej („Watch on more screens”) pasuje do `LIMIT_PATTERN` i dawał `limit` zamiast `no-session`. Ze znacznikiem błędu kolejność 3, 4 zostaje. Znaczniki (reguła 2, pole logowania) są szukane tylko w tagach, a reguła 1 usuwa też `template`, jednym przejściem od lewej.

`ACCOUNT_IN_USE_PATTERN` (decyzja 2026-12-22 (auto)): angielska gałąź `in use on another` z `LIMIT_PATTERN` (komunikat Netflixa „Your account is in use on another device”, badanie [30]) plus polskie formy: `/in use on another|używan\p{L}* na innym|konto[^.]{0,40}w użyciu/iu`. Sprawdzany przed `LIMIT_PATTERN`, bo angielski tekst pasuje do obu. Brak prawdziwego zrzutu tego komunikatu: fixture jest syntetyczny (`.synthetic` w nazwie); prawdziwy tekst sprawdza pierwszy żywy bieg (lista Live niżej).

Decyzja (2026-12-22 (auto)): `classifyPage` zwraca klasę `account-in-use` z powodem `limit`; verify (2) „fixture konto w użyciu daje `limit`” znaczy powód. Test sprawdza obie wartości.

Ryzyko dla 7.5 (nie zmienia tego planu): kolejność z pliku stawia `/ProfilesGate` przed `/search` i `/title/<id>`. Gdy żywa brama zostaje po wejściu na `/ProfilesGate`, następne strony mogą pokazać bramę. Dev zapisuje to jedną linią dla wpisu 5 (`tickets.py note … 5 "…"`) i w Implementation Notes.

## Verification

**Commands:**
- `node --test tools/drift-probe-screens.test.mjs` -- expected: exit 0, każdy wiersz macierzy ma test, 0 `skip`/`todo`.
- `npm ci` w `web/` (gdy brak `web/node_modules`), potem `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-screens.d.mts` -- expected: exit 0.
- `git status --short` po testach -- expected: tylko pliki tego ticketu.
- `tools/run-gates.ps1` w tle, limit czasu ≥ 45 min, cały log do pliku z briefu dev -- expected: `GATE PASS`, `MAP ... gap=<n>` bez wzrostu `gap`, w `inventory\node.jsonl` wiersze `tools/drift-probe-screens.test.mjs#…` z `PASS`. Bramka biegnie `dotnet test --filter "Category!=Desktop"` i `check-checks-module.ps1 -NoDesktop`.

**Live (not-applicable: live checks off):** każda pozycja niżej to `not-applicable`, powód `live checks off`.
- Na kopii zalogowanego profilu `https://www.netflix.com/ProfilesGate` pokazuje bramę profili, a `classifyPage` daje `ok`. — not-applicable, live checks off
- Na koncie `https://www.netflix.com/search?q=1`, `/title/<id>` i `/browse?jbv=<id>` z `<id>` z żywego `/browse` dają strony, które `classifyPage` ocenia `ok`. — not-applicable, live checks off
- Prawdziwy komunikat „konto w użyciu” (polski i angielski) pasuje do `ACCOUNT_IN_USE_PATTERN` albo `LIMIT_PATTERN` i daje powód `limit`. — not-applicable, live checks off
- Żywa strona logowania daje `no-session`. — not-applicable, live checks off
- `classifyPage` na przechwyconych żywych `/browse`, `/search` i `/title/<id>` (z inline `script` i komentarzami React) daje `ok`. — not-applicable, live checks off
- `cardIdFromBrowse` na żywym `/browse` daje `jbv` (kształt `href` żywej karty). — not-applicable, live checks off
- Wylogowane wejście na `/browse` daje `no-session` (także przekierowanie na stronę startową, `DW-NEW-7.4-2`). — not-applicable, live checks off

**Record (etap dev, ran on ALDER, board `B760 Pro RS/D4`):**

| Polecenie | Kod wyjścia | Commit | Czas |
|---|---|---|---|
| `node --test tools/drift-probe-screens.test.mjs` (log `%TEMP%\mediastation-briefs\7.4-dev-test-1.log`): 23 testy, 23 pass, 0 fail, 0 skip, 0 todo; czerwonych testów brak | 0 | `91054fc6bb5792e152ff43fd542a720196cc1821` (kod i testy po review) | < 1 s |
| `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-screens.d.mts` | 0 | `cd94f7a034e4319e9463960bca2f01299156cd46` | < 10 s |
| `tools/run-gates.ps1` (w tle; log `%TEMP%\gate-7.4-dev.log`): `GATE PASS`, `MAP covered=33 live-only=252 gap=0`, `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER node passed=202 failed=0 skipped=0`, `RUNNER selftest passed=5334 failed=0 skipped=0`, `RUNNER check passed=1836 failed=0 skipped=16`, `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; krok `selftests` PASS (1096,3 s) | 0 | `cd94f7a034e4319e9463960bca2f01299156cd46` | 3049 s od startu do końca, razem z czekaniem na mutex bramki (inny bieg bramki trzymał go; kroki własne zakończyły się PASS, `dotnet-test` 147,0 s) |
| `git status --short` po bramce | 0 | `cd94f7a034e4319e9463960bca2f01299156cd46` | czysto: bez zmian poza plikami ticketu |

Uwagi do rekordu:
- Pierwszy start bramki (przed poprawkami z review) zatrzymałem, zanim wziął mutex; zielony jest drugi bieg, na kodzie po review.
- `gap` bez wzrostu: `MAP ... gap=0`. Nowy plik `tools/drift-probe-screens.test.mjs` trafia do kroku `selftests` przez glob `tools/*.test.mjs`; wiersze `inventory\node.jsonl` tego biegu nie dały się odczytać (katalog dziennika bramki jest tymczasowy i znika po biegu), więc dowodem jest `RUNNER node passed=202 failed=0 skipped=0` i `PASS selftests`. To nie jest odczyt wierszy `tools/drift-probe-screens.test.mjs#…`.
- Żadnego testu z `Category=Desktop`, żadnego żywego checku, aplikacji ani Edge z oknem w tym etapie.

## Independent review

Etap review (`bmad-review`, pełny: soczewki adversarial, edge-case-hunter, verification-gap), ran on ALDER (board `B760 Pro RS/D4`), 2026-12-22. Diff gałęzi względem `3e23ab4e892aae90aab079176e7b26968bf700f8`, HEAD `6a923a14`; ten plan jako `claims` dla edge-case. `also_consider`: oczyszczanie HTML i `&amp;` sprawdzone tylko na fixture'ach.

**Wynik:** 25 uwag (adversarial 15, edge-case 8, verification-gap 2): patch 19, defer 4, reject 2. Kilka soczewek zgłosiło to samo; grupy niżej.

**Patche** (commit `8ea6710b`, kod i testy; ten commit: plan i `deferred-work.md`):
- `[patch]` `<!--` w inline `script` otwierał komentarz do następnego `-->` i zjadał `nav-home` (adversarial 1, edge 1, verification-gap 1; odtworzone: wynik `other` zamiast `ok`) — `withoutInertContent` usuwa komentarze, `script`, `style`, `noscript` jednym przejściem od lewej; test z `var s="<!--"` i separatorem `<!-- -->`.
- `[patch]` Własny element `<style-x>`, `<script-loader>` brany za tag nieaktywny (edge 2) — nazwa tagu kończy się spacją, `>` albo `/`; test.
- `[patch]` Treść `template` liczona jako strona (edge 3, adversarial 5 w części `template`) — `template` w zbiorze tagów nieaktywnych; test.
- `[patch]` `cardIdFromBrowse` brał kartę z komentarza albo skryptu (edge 4) — szuka w HTML bez treści nieaktywnej; test.
- `[patch]` `class="error-page"` albo `data-uia="…"` w widocznym tekście dawało znacznik (`outerHTML` nie zamienia cudzysłowu w tekście) (edge 5) — znaczniki szukane tylko w tagach; wzorce `data-uia` kompilowane raz (adversarial 8, część o wydajności); test.
- `[patch]` Strona logowania z tekstem planów („Watch on more screens”) dawała `limit` zamiast `no-session` (adversarial 2, edge 7) — strona logowania bez znacznika błędu jest `no-session` przed regułą limitu (Design Notes, zmiana kolejności (auto)); ze znacznikiem błędu tekst limitu nadal wygrywa; test.
- `[patch]` Kształt `href` żywej karty (`/watch/<id>?…&amp;jbv=`) bez testu (verification-gap 2, adversarial 4 w części kształtu) — test pętli po pięciu kształtach, porównany z odczytem `URL.searchParams`, jak w żywych checkach.
- `[patch]` Luki testów oczyszczania (adversarial 11: `<!--` w skrypcie, `</SCRIPT >` wielkimi literami) — testy wyżej. Strona pełnej wielkości: w `DW-NEW-7.4-3`.
- `[patch]` „20 testów” w Implementation Notes wobec 23 w Record (adversarial 13, edge 8) — poprawione. Pole `review_loop_iteration` zostaje: to pole etapu dev.
- `[patch]` Lista Live bez najbardziej ryzykownych punktów (adversarial 14) — trzy pozycje dodane (oczyszczanie na żywych stronach, `jbv` z żywego `/browse`, wylogowanie).
- `[patch]` Dowód, że bramka liczy nowy plik testów (adversarial 12) — ten bieg: `RUNNER node passed=206` wobec `202` w biegu dev; różnica 4 to dokładnie 4 nowe testy tego review, więc `tools/drift-probe-screens.test.mjs` jest w kroku `selftests`.
- `[patch]` Brak nowej linii na końcu `deferred-work.md` (adversarial 15) — dodana.

**Odroczone:**
- `[defer]` Wylogowana sesja na stronie startowej (`/`, `/pl/`) daje `other` (adversarial 3, edge 6) — `DW-NEW-7.4-2`: brak zrzutu strony startowej, znacznik ustala pierwszy żywy bieg (7.5).
- `[defer]` Tekst limitu z całej strony, z elementami ukrytymi (adversarial 5 w części `hidden`, adversarial 6), i `ACCOUNT_IN_USE_PATTERN` przez granice elementów (adversarial 7) — `DW-NEW-7.4-3`: wymaga prawdziwych zrzutów (7.5).

**Odrzucone:**
- `[reject]` `resolveStepUrl` skleja origin i ścieżkę (adversarial 9) — jak w review pass dev: kroki pochodzą z `buildProbePlan`, origin z `BASE`; zły adres odrzuca `accountReadAllows`, więc nie otwiera innej strony. Encje `&#38;`/`&#x26;` (adversarial 4): serializacja DOM pisze `&amp;`.
- `[reject]` Brak oczekiwanego ekranu w `classifyPage` (adversarial 10) — już odroczone jako `DW-NEW-7.4-1` (7.5). Bezpańskie cudzysłowy w tagach (adversarial 8, reszta): poprawny `outerHTML` ich nie ma.

**Weryfikacja** (ran on ALDER, board `B760 Pro RS/D4`):

| Polecenie | Kod wyjścia | Commit | Wynik |
|---|---|---|---|
| `node --test tools/drift-probe-screens.test.mjs` (log `%TEMP%\mediastation-briefs\7.4-review-test-1.log`) | 0 | `8ea6710b` (przed commitem, ten sam kod) | 27 testów, 27 pass, 0 fail, 0 skip, 0 todo |
| Nowe testy na module z `6a923a14` (kopia tymczasowa, usunięta) | 1 | `6a923a14` | 4 nowe testy czerwone, test kształtów `href` zielony (strażnik regresji) — testy łapią naprawione błędy |
| `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-screens.d.mts` | 0 | `8ea6710b` | bez błędów |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 7.4-review` (log `%TEMP%\mediastation-briefs\7.4-review-gate.log`) | 0 | `8ea6710b` | `GATE PASS`; `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`; `RUNNER node passed=206 failed=0 skipped=0`; `RUNNER selftest passed=5334 failed=0 skipped=0`; `RUNNER check passed=1836 failed=0 skipped=16`; `CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0`; `MAP covered=33 live-only=252 gap=0` (bez wzrostu `gap`); krok `selftests` PASS (1056,9 s) |

`verify` ticketu: (1) i (2) przez testy wyżej; (3) tabela tras i wynik `loadProbePlan()` bez zmian (test R4-P1 zielony). Pozycje żywe: `not-applicable`, powód `live checks off`. Żadnego testu `Category=Desktop`, żywego checku, aplikacji ani Edge z oknem.

## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`, bez podagenta), ran on ALDER (board `B760 Pro RS/D4`), baza `3e23ab4e892aae90aab079176e7b26968bf700f8`.

**Zmiana:** nowy moduł `tools/drift-probe-screens.mjs` z czystymi funkcjami dla 7.5 i 7.7: `buildProbePlan`, `loadProbePlan` (plan kroków z wpisów `probe: true`, trasa adresem, `allowedPaths`, odmowa `/watch`), `cardIdFromBrowse`, `resolveStepUrl`, `pageText` i `classifyPage` (`ok`, `limit`, `account-in-use`, `no-session`, `other`, z powodem AD-22). Plan repo: 5 kroków (`browse`, `modal`, `profiles`, `search`, `title`), `dropped` pusty, `allowedPaths` `['/browse', '/ProfilesGate', '/search', '/title/*']`.

**Pliki:**
- `tools/drift-probe-screens.mjs`: moduł.
- `tools/drift-probe-screens.d.mts`: typy eksportów.
- `tools/drift-probe-screens.test.mjs`: 23 testy (R4-P1…R4-P6, R6-C1…R6-C7 i przypadki brzegowe).
- `tools/fixtures/drift-probe-account-in-use.synthetic.html`: fixture syntetyczny „konto w użyciu”.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: wpis `DW-NEW-7.4-1`.
- ten plan (Implementation Notes, Review Triage Log, Verification).

**Review (4 soczewki, 30 uwag):** high 0, medium 9, low 15, false 3, maybe-false 3. Patche (7 grup): znaczniki szukane po usunięciu komentarzy, `script`, `style`, `noscript`; wzorzec tagu w `pageText` z cudzysłowami; `cardIdFromBrowse` czyta `&amp;jbv=` i odrzuca `jbv=12abc`; testy dla strony członka ze znacznikiem błędu (trzy klasy), dla znacznika `<a>` `nav-home`, dla widocznego tekstu limitu na stronie członka (R6-C7) i dla adresu, którego `URL` nie parsuje. Odroczone: 1 (`medium`), `DW-NEW-7.4-1`: brama profili daje `ok` na każdym kroku; naprawa w 7.5. Odrzucone: 15 uwag z zapisanym powodem w `## Review Triage Log`.

**Follow-up review recommendation:** `true`. Patch objął 4 wpisy o poziomie `medium` (znaczniki w oczyszczonym HTML, `&amp;jbv`, test strony członka z błędem, test R6-C7). Nienaprawdzone ryzyko: oczyszczanie komentarzy i skryptów regułami tekstowymi i odczyt `&amp;` są sprawdzone tylko na fixture'ach i małych przykładach, nie na serializacji prawdziwego DOM Netflixa (żywe checki wyłączone). `high` patchy: 0.

**Weryfikacja:** zob. `## Verification`, Record: testy węzła 23/23, `tsc --strict` 0, `GATE PASS`, `MAP ... gap=0`.

**Ryzyka resztkowe:** `ACCOUNT_IN_USE_PATTERN` ma tylko fixture syntetyczny, więc pierwszy żywy bieg sprawdza prawdziwy komunikat. `classifyPage` daje bramie profili `ok` (`DW-NEW-7.4-1`). Linia dla wpisu 5 (`tickets.py note`) nie zapisała się (`store is nimbalyst`): idzie pod `Open` w handoffie.
