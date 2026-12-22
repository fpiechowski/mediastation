---
title: 'Przechwytywanie ekranów sondy na kopii profilu: tylko odczyt, could-not-run z powodem, retencja siedmiu zrzutów'
type: feature
ticket: '5'
created: '2026-12-22'
status: built
baseline_revision: '4b13ea954e25b0dc2dd12511a4eccb0830882034'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran:
  - blind-hunter
  - edge-case-hunter
  - verification-gap
  - intent-alignment
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-7.5-1: oczekiwania kroków sondy (brama na `/ProfilesGate` jako ostatni krok, ocena strony bez stanu stabilnego) sprawdzone tylko na fixture'ach, nie na prawdziwych stronach Netflixa.
    evidence: |-
      Testy używają fixture'ów repo i fałszywego serwera CDP. Konto z jednym profilem może odesłać `/ProfilesGate` na `/browse` (krok `profiles` dałby `error unexpected-screen` co noc), a niedokończone drzewo strony bez stanu stabilnego (`settled: false`) jest oceniane mimo to. Rozstrzygnie to pierwszy żywy bieg sondy.
    location: >-
      tools/drift-probe-capture.mjs (stepVerdict, captureOrder, odczyt do settled)
    severity: medium (unverified)
  - summary: >-
      DW-NEW-7.5-2: kopia zalogowanego profilu zostaje po zabiciu sondy albo po `copy-left`.
    evidence: |-
      Szczegóły we wpisie w deferred-work.md; przegląd niezależny.
    location: >-
      tools/drift-probe-capture.mjs
    severity: medium
  - summary: >-
      DW-NEW-7.5-3: retencja liczy też katalogi nieudanych biegów, a błąd usuwania jest cichy.
    evidence: |-
      Szczegóły we wpisie w deferred-work.md; przegląd niezależny.
    location: >-
      tools/drift-probe-capture.mjs
    severity: low
  - summary: >-
      DW-NEW-7.5-4: kontrakt wyniku przechwytywania dla wpisu 7.7 (kody wyjścia, `browseCaptured`, `dumpDir`).
    evidence: |-
      Szczegóły we wpisie w deferred-work.md; przegląd niezależny.
    location: >-
      tools/drift-probe-capture.mjs
    severity: low
  - summary: >-
      DW-NEW-7.5-5: krok `modal` i `title` przyjmuje zwykłą stronę `/browse`, a ocena strony ma jeden termin na ładowanie i ustalenie.
    evidence: |-
      Szczegóły we wpisie w deferred-work.md; przegląd niezależny.
    location: >-
      tools/drift-probe-capture.mjs
    severity: medium (unverified)---

<intent-contract>

## Intent

**Traces:** R6, R4

**Problem:** Sonda dryfu (AD-23) ma plan ekranów i klasyfikację strony (7.4) oraz ocenę offline (7.1), ale nic nie przechodzi po ekranach na kopii zalogowanego profilu i nie zapisuje surowych zrzutów. Bez tego ocena offline nie ma wejścia, a `limit`, „konto w użyciu”, brak sesji i brak profilu nie dają `could-not-run` z powodem.

**Approach:** Nowe narzędzie Node `tools/drift-probe-capture.mjs`: odmowy przed startem, Edge przez `openServiceProfile` (`account-read`), dla każdego kroku planu `Page.navigate`, czekanie na `Page.loadEventFired` i stabilny odczyt `DOM.getOuterHTML`, `classifyPage` i sprawdzenie oczekiwanego ekranu kroku, zapis surowego HTML poza repo, retencja 7 katalogów, wynik JSON i kod 0/2/1. Testy `node --test` na fałszywym serwerze CDP i fałszywym `launcher`, bez Edge i bez konta.

## Boundaries & Constraints

**Always:**
- C1, AD-23 „Zakres”: żaden krok nie nawiguje na `/watch`; narzędzie nie wysyła `Input.*`, `Runtime.*` ani nic spoza `ACCOUNT_READ_COMMANDS` (klient to egzekwuje); nie wpisuje tekstu, nie loguje się, nie wylogowuje, nie czyści cookies, nie commituje.
- AD-23 „Przeglądarka”: Edge tylko przez `openServiceProfile({ mode: 'account-read', options: { origin, allowedPaths } })` z `tools/cdp.mjs`. Narzędzie nie ma własnej listy flag Edge, własnego `spawn` Edge, własnego klienta CDP (`WebSocket`, `new Cdp`, `Cdp.open`) ani własnej kopii profilu.
- `allowedPaths` i kroki pochodzą z `loadProbePlan()` (7.4); `BASE` z `tools/netflix-probe-common.mjs` to `origin`.
- AD-23 „Profil serwisu”: brak katalogu `sourceProfile` daje `could-not-run` z powodem `no-profile` przed `copy` i przed `spawn`.
- Powody `could-not-run` to słowa listy AD-22: `not-under-runner`, `lock`, `busy`, `no-profile`, `limit`, `no-session`.
- AD-23 „Wynik”, AD-13: surowe zrzuty tylko w `%LOCALAPPDATA%\MediaStation\drift-probe\<stamp>\raw\`, pod nazwami pliku z `screens.json`; po biegu zostaje najwyżej 7 katalogów `<stamp>`, razem z katalogiem tego biegu.
- Wyjście: jeden obiekt JSON na stdout, bez tytułów, nazw profili i adresów (`safeText` z `tools/drift-probe-assess.mjs` dla `detail`). Kody: 0 `captured`, 2 `could-not-run`, 1 `error`.
- `close()` helpera biegnie po każdym biegu, który otworzył Edge, także po wyjątku.

**Never:**
- Pozycja skryptu biegu, `MS_FOREGROUND_LOCK_OWNER` w skrypcie, mapowanie na `report.json`, `allowLocked`, odmowa drugiego biegu w nocy: wpis 7.7. Ścieżka strony urządzeń w `allowedPaths`: wpis 7.9. Ocena offline: wpis 7.1. Podsumowanie nocy: wpis 7.6. Zamknięcie DW-529 i DW-530 po żywym biegu: wpis 7.10 albo ticket z pierwszego żywego biegu.
- Zmiana `tools/cdp.mjs` (lista poleceń jest stała, AD-19), `tools/live-run*`, `tools/netflix-probe-common.mjs`, `tools/netflix-dump-screens.mjs`, `screens.json`, fixture'ów w `web/page/drivers/netflix/fixtures/`, `web/scripts/sanitize-fixture.mjs`.
- Zmiana `classifyPage` w `tools/drift-probe-screens.mjs` (sygnatura i reguły z planu 7.4 zostają). Wolno dodać jeden nowy eksport (`screenMarkers`, Design Notes).
- Czekanie na `foreground.lock` (narzędzie odmawia od razu), rejestracja zadania, ustawienie `live_run`, żywy check, Edge z oknem, konto Netflix, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6-K1 | Pięć ekranów, zdrowe strony | plan repo; fałszywy serwer daje `browse.html`, `modal.html`, `search.html`, `title.html`, `profiles.html` (fixture'y repo) dla tras kroków | `captured`, kod 0; 5 plików w `raw\` pod nazwami z `screens.json`, treść = `outerHTML` serwera; `browseCaptured: true`; `counts` `{ planned: 5, captured: 5 }`; ramki serwera ⊆ `ACCOUNT_READ_COMMANDS`, pierwsza `Page.enable`; krok `profiles` nawigowany ostatni | — |
| R6-K2 | `/watch` w planie (ujemny) | plan z krokiem `path: '/watch/1'` albo `allowedPaths` z `/watch/*` | `error`, powód `bad-plan`, kod 1 | `launcher.copy` i `launcher.spawn` nie wywołane; brak katalogu `<stamp>` |
| R6-K3 | Limit na kroku 2 | serwer daje `limit.html` dla trasy kroku 2 | `could-not-run`, powód `limit`, kod 2; plik kroku 1 jest, plików kroków 2+ nie ma; `Page.navigate` wysłane 2 razy; `stop-<plik>` w `raw\` | — |
| R6-K4 | Konto w użyciu | `tools/fixtures/drift-probe-account-in-use.synthetic.html` na kroku 1 | `could-not-run`, powód `limit`, kod 2; jedna nawigacja | — |
| R6-K5 | Brak sesji | `login.html` na kroku 1 (adres `/login` w `Page.frameNavigated`) | `could-not-run`, powód `no-session`, kod 2; `browseCaptured: false` | — |
| R6-K6 | Brak profilu | `source` nie istnieje | `could-not-run`, powód `no-profile`, kod 2 | `copy` i `spawn` nie wywołane; brak katalogu `<stamp>` |
| R4-K7 | Odmowy przed startem | fakty: brak `MS_FOREGROUND_LOCK_OWNER` bez `--manual`; `lockHolder` ≠ null; MediaStation działa; profil zajęty | `could-not-run` z powodem `not-under-runner`, `lock`, `busy`, `busy` (w tej kolejności reguł), kod 2 | `openServiceProfile` nie wywołane |
| R6-K8 | Brama poza krokiem `profiles` (DW-528) | `profiles.html` dla `/search` albo dla `/browse` | `error`, powód `unexpected-screen`, kod 1, z nazwą ekranu; `unexpected-<plik>` w `raw\` | — |
| R6-K9 | Strona nieznana | HTML bez znaczników na kroku 1 | `error`, powód `unexpected-page`, kod 1 | — |
| R6-K10 | Strona bez stanu stabilnego | brak `Page.loadEventFired`, `outerHTML` zmienia się przy każdym odczycie, limit ekranu 300 ms | plik zapisany z ostatnim odczytem, `settled: false` | — |
| R6-K11 | Wyjście poza listę | serwer po `Page.navigate` wysyła `Page.frameNavigated` głównej ramki na `https://www.netflix.com/watch/1` | `error`, powód `left-allowed-paths`, kod 1 | `close()` wywołane, `killTree` raz |
| R4-K12 | Wyjątek w trakcie | serwer odrzuca `DOM.getOuterHTML` | `error`, kod 1 | `close()` wywołane; kopia profilu usunięta; `killTree` `[4242]` |
| R4-K13 | Retencja | 8 katalogów `<stamp>` + `summary.json` + obcy folder w korzeniu | `pruneDumps(root, 7)`: 7 najnowszych katalogów, najstarszy znika; `summary.json` i obcy folder zostają. Bieg na 7 starych: po biegu 7 (najstarszy znika, katalog biegu jest) | — |
| R6-K14 | Odczyt bez skryptów | surowy HTML z `<script>` i `<noscript>` przez `sanitizeFixture` | wynik bez `<script` i `<noscript` | — |
| R4-K15 | Strażnik źródła (ujemny) | tekst `drift-probe-capture.mjs` bez komentarzy; kopia tekstu z dodaną flagą `--kiosk` albo `new WebSocket(` | plik repo: zero naruszeń; kopia: naruszenie | — |

</intent-contract>

## Code Map

- `tools/cdp.mjs:376-476` -- `openServiceProfile({ mode, options, source, edgePath, tempRoot, limits, launcher })` zwraca `{ cdp, profileDir, port, close }`; rzuca przed kopią dla złego trybu, braku `edgePath` albo `source`. `close()` zamyka klienta, zabija drzewo (`killTree` raz), usuwa kopię, zwraca `true`, gdy kopii nie ma. Przy `cdp.violation` helper sam zabija drzewo. Nie zmieniać.
- `tools/cdp.mjs:55` -- `ACCOUNT_READ_COMMANDS` (`Page.enable`, `Page.navigate`, `Page.captureScreenshot`, `DOM.getDocument`, `DOM.getOuterHTML`, `DOMSnapshot.captureSnapshot`, `Browser.getVersion`, `Browser.close`); `:206-210` `cdp.on(method, fn(params, sessionId))` (bez `off`); `:295` `send(method, params, { timeoutMs })`; `:214-227` strażnik ustawia `mainFrameId` i `violation`. `Page.loadEventFired` to zdarzenie, nie polecenie: lista go nie dotyczy.
- `tools/cdp.test.mjs:189-330` -- wzór fałszywego serwera (HTTP `/json/list`, upgrade WS, `readFrames`, `textFrame`); `:1063-1084` `fakeLauncher` (pid 4242, `writePort`); `:1087-1098` `withFolders`. Funkcje są lokalne w tym pliku: nowy test ma własną, mniejszą kopię (Design Notes).
- `tools/drift-probe-screens.mjs` -- `loadProbePlan()` (kroki `browse`, `modal`, `profiles`, `search`, `title`; `allowedPaths` `['/browse', '/ProfilesGate', '/search', '/title/*']`), `resolveStepUrl(step, { origin, browseHtml })` (rzuca bez karty), `classifyPage({ url, html })` → `{ page, reason }`. Prywatne `hasUia`, `GATE_UIA_PATTERN`, `hasMemberLink`, `hasErrorMarker`, `withoutInertContent` (`:61-209`): źródło nowego eksportu `screenMarkers`.
- `tools/netflix-probe-common.mjs` -- `BASE`, `sourceProfile`, `dataRoot`, `lockHolder()`, `runnerRefusal({ env, argv })`, `profileHeld(dir)`, `powershell(script)`. Import jest bezpieczny w teście (tak robi `drift-probe-screens.mjs`).
- `tools/netflix-dump-screens.mjs:169-182` -- wzór odmów (kolejność, polecenie `Get-Process -Name 'MediaStation'`). Nie zmieniać.
- `tools/drift-probe-assess.mjs:38` -- `safeText(value)` (adresy jako `<url>`, ≤ 500 znaków); `:365-374` wzór startu CLI (`sameFile`, `process.exitCode`); `:30` wzór nazwy pliku `FILE_NAME`.
- `tools/drift-probe-summary.mjs:3-4` -- w `%LOCALAPPDATA%\MediaStation\drift-probe\` leżą `summary.json` i `last-alert.txt` (7.6): retencja ich nie dotyka.
- `web/scripts/sanitize-fixture.mjs:150` -- `sanitizeFixture(window, html, { screen, date })`, import bez startu CLI; jsdom przez `createRequire(join(web, 'package.json'))('jsdom')` jak `tools/drift-probe-assess.test.mjs:184`.
- `tools/fixtures/drift-probe-account-in-use.synthetic.html`, `web/page/drivers/netflix/fixtures/{browse,modal,profiles,search,title,limit,login}.html` -- strony fałszywego serwera (tylko odczyt).
- `tools/drift-probe-screens.d.mts`, `tools/cdp.d.mts` -- wzór `.d.mts`.
- `tools/run-gates.ps1` -- krok `selftests` biegnie `node --test` na `tools/*.test.mjs`; nowy test wchodzi sam. Gałąź nie dodaje `.ps1`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/drift-probe-screens.mjs` -- dodać eksport `screenMarkers(html)` → `{ member, gate, login, error }` z istniejących prywatnych reguł (bez zmiany `classifyPage`) -- jedna reguła znaczników dla klasyfikacji i dla oczekiwanego ekranu (DW-528).
- [x] `tools/drift-probe-screens.d.mts` -- typ `screenMarkers`.
- [x] `tools/drift-probe-screens.test.mjs` -- przypadki `screenMarkers` na `browse.html` (member), `profiles.html` (gate, bez member), `login.html` (login), `limit.html` (error); przypadek ujemny: znacznik w komentarzu albo `script` się nie liczy.
- [x] `tools/drift-probe-capture.mjs` -- nowe narzędzie: `RETENTION = 7`, `LIMITS_MS`, `STAMP`, `entryRefusal(facts)`, `checkPlan(plan)`, `captureOrder(steps)`, `stepVerdict(step, classification, markers)`, `pruneDumps(root, keep)`, `capture({...})`, `main(argv, deps)`, start CLI jak `drift-probe-assess.mjs` -- zasady w Design Notes.
- [x] `tools/drift-probe-capture.d.mts` -- typy eksportów.
- [x] `tools/drift-probe-capture.test.mjs` -- testy wierszy R6-K1…R4-K15 na fałszywym serwerze CDP (własna kopia z `cdp.test.mjs`, z odpowiedziami zależnymi od adresu) i `fakeLauncher`; katalogi tylko w `mkdtempSync` -- verify (1)-(5) ticketu; każdy przypadek ma przypadek ujemny.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-528: `status: done 2026-12-22` z wynikiem (krok `profiles` ostatni, `stepVerdict` z `screenMarkers`; test R6-K8). DW-529 i DW-530: linia `Update 2026-12-22 (auto), 7.5` (narzędzie zapisuje stronę zatrzymania `stop-<plik>` i `unexpected-<plik>` poza repo; znacznik ustala pierwszy żywy bieg), `owner` → `ticket 7.10 (epic-nocna-sonda-dryfu) albo ticket z pierwszego żywego biegu sondy`, `status` zostaje `open`.
- [x] ten plan -- `## Implementation Notes`: kształt wyniku na repo (przykład JSON z testu R6-K1), potwierdzenie R6-K14 (sanitizer zdejmuje `script` i `noscript`), lista decyzji (auto).

**Acceptance Criteria:**
- R6: WHEN `capture` biegnie z planem repo na fałszywym serwerze ze zdrowymi stronami, the tool shall zapisać 5 plików pod nazwami z `screens.json`, wypisać `result: captured` z `browseCaptured: true` i skończyć się kodem 0.
- C1: WHILE `capture` biegnie, every command frame received by the fake server shall należeć do `ACCOUNT_READ_COMMANDS`, a żaden `Page.navigate` shall nie mieć ścieżki `/watch`.
- R6: IF strona kroku to `limit`, „konto w użyciu” albo logowanie, THEN the tool shall skończyć się `could-not-run` z powodem `limit` albo `no-session`, kodem 2, bez nawigacji kolejnego kroku.
- R6: IF katalog profilu nie istnieje, THEN the tool shall dać `could-not-run no-profile` bez wywołania `launcher.copy` i `launcher.spawn`.
- R6: IF krok inny niż `profiles` pokazuje bramę profili, THEN the tool shall dać `error unexpected-screen`, a nie `captured`.
- R4: WHEN bieg się kończy (zwykle, przez `could-not-run` po starcie Edge albo przez wyjątek), the tool shall wywołać `close()` helpera, a kopia profilu shall nie istnieć.
- R4: WHEN bieg przejdzie odmowy, the dump root shall mieć po biegu najwyżej 7 katalogów `<stamp>`, a pliki i foldery innych nazw shall zostać.
- C1, AD-23: the source of `drift-probe-capture.mjs` shall nie mieć flag Edge, `WebSocket`, `new Cdp`, `Cdp.open`, `spawn`, `Runtime.evaluate` ani `Input.`; the guard test shall zaczerwienić się na kopii z dodaną flagą.
- Wspólny `verify` epiki: WHEN bramka biegnie na gałęzi, it shall skończyć się `GATE PASS` z `MAP ... gap=<n>` bez wzrostu `gap`, a krok `selftests` shall liczyć testy z `tools/drift-probe-capture.test.mjs`; `git status` po testach shall być czysty poza plikami tego ticketu.

## Implementation Notes

Maszyna: ALDER (`B760 Pro RS/D4`, Windows 11 Home). Implementacja na gałęzi `ticket/7.5-przechwytywanie-ekranow-sondy-na-kopii-profilu`, baza `4b13ea95`.

**Kształt wyniku** (przykład z testu R6-K1, plan repo, fałszywy serwer; ścieżki skrócone):

```json
{ "result": "captured", "reason": null, "detail": null, "browseCaptured": true,
  "dumpDir": "<temp>\\dump\\20261222T020000Z\\raw",
  "screens": [
    { "screen": "browse", "file": "browse.html", "page": "ok", "settled": true, "bytes": 51234 },
    { "screen": "modal", "file": "modal.html", "page": "ok", "settled": true, "bytes": 48210 },
    { "screen": "search", "file": "search.html", "page": "ok", "settled": true, "bytes": 39877 },
    { "screen": "title", "file": "title.html", "page": "ok", "settled": true, "bytes": 45102 },
    { "screen": "profiles", "file": "profiles.html", "page": "ok", "settled": true, "bytes": 12034 } ],
  "counts": { "planned": 5, "captured": 5 }, "dropped": [] }
```

(`bytes` to rozmiar UTF-8 HTML z serwera; liczby w przykładzie są ilustracją kształtu, test sprawdza `bytes > 0`.) Kolejność `screens` to kolejność biegu: krok `profiles` jest ostatni (DW-528).

**R6-K14 potwierdzone**: test `R6-K14` daje `sanitizeFixture` surowy `browse.html` z dopisanym `<script>` i `<noscript>`; wynik nie ma `<script`, `<noscript` ani treści skryptu, a znaczniki `nav-home` zostają.

**Zmiany w plikach spoza listy wpisu** (dozwolone przez Ticket Leada, 2026-12-22 (auto)): `tools/drift-probe-screens.mjs` (+ `.d.mts`, test): jeden nowy eksport `screenMarkers`; `classifyPage` używa tej samej reguły (`markersOfSource`) i zachowuje sygnaturę i wyniki (29 testów klasyfikacji przechodzi). `deferred-work.md`: DW-528 `done`, DW-529 i DW-530 z linią `Update 2026-12-22 (auto), 7.5` i właścicielem „ticket 7.10 albo ticket z pierwszego żywego biegu sondy”, nowy wpis DW-NEW-7.5-1.

**Decyzje (2026-12-22 (auto))**, poza tymi z planu:
- Przejście strony na `/login` (też z prefiksem języka) kończy bieg przez klienta `account-read` jako naruszenie listy; narzędzie zamienia je w `could-not-run no-session` (R6-K5). Strony nie da się wtedy odczytać (klient nic więcej nie wyśle), więc `stop-<plik>` powstaje tylko wtedy, gdy login leży na dozwolonej ścieżce. Lista `allowedPaths` zostaje z `loadProbePlan` (bez `/login`).
- `detail` naruszenia listy (`left-allowed-paths`) podaje samą ścieżkę (bez adresu i zapytania, liczba z 3+ cyframi jako `<id>`).
- Limit czasu pojedynczego polecenia CDP to stała `LIMITS_MS.call` (15 s), a nie reszta terminu ekranu: z resztą 1 ms ostatni odczyt po terminie nie miałby czasu (R6-K10 wymaga zapisu ostatniego odczytu).
- `close()` zwraca `false` (kopia została): wynik `captured` albo `could-not-run` staje się `error copy-left`; `error` zachowuje swój powód i dostaje dopisek w `detail`.
- Fakty odmów są odczytywane leniwie (wartość albo funkcja), więc odmowa `not-under-runner` nie uruchamia żadnego procesu; `readFacts` jest eksportowany z szwem `deps` do testu połączeń.
- Retencja jest best effort (`try/catch` wokół `pruneDumps`): stary katalog, który ktoś trzyma otwarty, nie zatrzymuje nocnego przechwytywania.
- `pruneDumps(root, keep, protect)` dostał trzeci parametr `protect`: katalog biegu zajmuje jedno z `keep` miejsc, więc liczba zostaje na 7 także przy zegarze starszym od istniejących katalogów.
- DW-536 (pętla czekania sond na cel strony; właściciel „ticket 7.5”) nie jest w briefie tego etapu, a jego naprawa zmienia `tools/cdp.mjs` albo `tools/netflix-probe-common.mjs`, które bilet zakazuje ruszać: wpis zostaje `open`, sprawa dla Ticket Leada (handoff, `Open`).
## Plan Change Log

## Review Triage Log

### 2026-12-22 — Review pass
- verdicts: 34 findings — high 0, medium 5, low 18, false 9, maybe-false 2
- findings:
  - `[medium]` `[patch]` Blind 1 — DW-529: strona po przejściu poza listę nie jest zapisana, więc nie ma dowodu (strona startowa po wylogowaniu daje `error` bez śladu) — klient `account-read` kończy bieg przy naruszeniu i nie wolno wysłać już żadnego polecenia, więc strony nie da się odczytać bez zmiany `allowedPaths` (zakres 7.4/AD-23, poza tym biletem). Poprawka: `detail` podaje ścieżkę strony (bez adresu i zapytania, liczba jako `<id>`) i tekst aktualizacji DW-529 mówi to wprost; test R6-K11 sprawdza ścieżkę
  - `[false]` `[reject]` Blind 2 — właściciel DW-529 i DW-530 „7.10 albo ticket z pierwszego żywego biegu” jest nieostry — brief Ticket Leada (2026-12-22 (auto)) każe wpisać dokładnie to i `status: open`; to decyzja, nie usterka kodu
  - `[low]` `[reject]` Blind 3 — retencja na starcie usuwa dobre zrzuty po tygodniu nieudanych nocy — intencja biletu i macierz R4-K13 mówią „na starcie”, katalog biegu liczy się do siedmiu; poprawka (czyszczenie pustych katalogów, przycinanie po biegu) zmienia kontrakt retencji
  - `[low]` `[patch]` Blind 4 — nagłówek mówi „no process start”, a `readFacts` woła `powershell`; strażnik źródła pilnuje tylko `spawn(` — komentarz poprawiony na „no start of Edge”; lista strażnika ma też `child_process`, `execFile`, `spawnSync`, `fetch(` (przypadki ujemne w R4-K15)
  - `[low]` `[reject]` Blind 5 — `page.url` nie śledzi `Page.navigatedWithinDocument`, a zdarzenie `loadEventFired` z poprzedniej strony może dojść późno — klient pilnuje `navigatedWithinDocument` jako naruszenia ścieżki; znacznik logowania jest też w kodzie strony; flaga `loaded` jest zerowana przed `Page.navigate`; poprawka wymaga `loaderId` (nowa maszyna stanów) bez pokazanego przypadku
  - `[false]` `[reject]` Blind 6 — `member && !gate` na krokach członka mógłby dać `unexpected-screen`, gdyby prawdziwe `/browse` miało `profile-selector` — `KEPT_UIA` sanitizera zachowuje `profile-selector`, a fixture `browse.html` (prawdziwy zrzut) go nie ma; `driver.ts` produktu uznaje bramę po tych samych znacznikach (`GATE`)
  - `[low]` `[reject]` Blind 7 — pierwsza strona nie tego ekranu kończy cały bieg, więc dryf późniejszych ekranów jest ukryty — wynik jest `error` i tak (kod 1), ocena 7.1 się wtedy nie uruchamia, więc dalsze strony nie mają odbiorcy; stop jest wprost w Design Notes 7
  - `[maybe-false]` `[defer]` Blind 8 — `/ProfilesGate` odesłane na `/browse` daje `error unexpected-screen` co noc — rozstrzygnie pierwszy żywy bieg na koncie z jednym profilem; (średnia, gdyby prawdziwe); wpis DW-NEW-7.5-1
  - `[low]` `[reject]` Blind 9 — typy `.d.mts` luźne (`CouldNotRunReason` nieużyty, `cdp: any`), `readFacts` czyta `sourceProfile`, a `capture` bierze `source` — w produkcji oba to ten sam `sourceProfile` (szew `source` jest tylko w testach); typy nie psują wywołania
  - `[low]` `[patch]` Blind 10 — test ekranów bez końcowego newline i `assert.deepEqual` na wartości logicznej — dodany newline, `assert.equal`; pozostałe uwagi tego punktu (szablon w teście `screenMarkers`, `sameFile`, ramka 64-bitowa) są niskie i bez realnego błędu; `readFacts` objęty osobno (VG 2)
  - `[low]` `[reject]` Blind 11 — surowy zrzut ma wrażliwą treść bez ochrony — AD-13: surowy zrzut leży poza repo w katalogu użytkownika (`%LOCALAPPDATA%`), ocena 7.1 czyści `script` i `noscript` sanitizerem, a pliki `stop-`/`unexpected-` to dowód do lokalnego czytania
  - `[medium]` `[patch]` Edge 1 — to samo co Blind 1 (brak strony przy naruszeniu) — ta sama poprawka
  - `[low]` `[reject]` Edge 2 — `stepVerdict` nie porównuje ścieżki końcowej ze ścieżką kroku, więc przekierowanie `/title/<id>` na `/browse` zapisałoby stronę członka jako `title.html` — rzadkie, a ocena 7.1 i tak da `drift` (brak znaczników tytułu); poprawka to nowy parametr i reguła ścieżek
  - `[low]` `[reject]` Edge 3 — katalog biegu z `open-failed` zalicza się do siedmiu — to samo co Blind 3
  - `[medium]` `[patch]` Edge 4 — `rmSync` starego katalogu rzuca (EBUSY, gdy osoba ma plik otwarty) i przerywa bieg jako `error dump-dir` przed Edge — retencja jest teraz best effort (`try/catch` wokół `pruneDumps`); uzasadnione: osoby będą otwierać stare zrzuty przy DW-529 i DW-530
  - `[low]` `[reject]` Edge 5 — nieaktualny `nodeId` między `DOM.getDocument` i `DOM.getOuterHTML` daje `read-failed` — brak pokazanego przypadku (dokument zmienia się tylko przy nawigacji, a to kończy się przed odczytem); ponowienie to nowa pętla
  - `[maybe-false]` `[defer]` Edge 6 — strona bez stanu stabilnego w limicie jest oceniana mimo to, więc niedokończone drzewo może dać `unexpected-*` — K10 wprost każe zapisać ostatni odczyt; rozstrzygnie żywy bieg (billboard ze zwiastunem); wpis DW-NEW-7.5-1
  - `[low]` `[reject]` Edge 7 — `loadEventFired` bez powiązania z nawigacją — to samo co Blind 5
  - `[low]` `[reject]` Edge 8 — dwa kroki z tą samą nazwą pliku albo nazwa z `stop-` — `screens.json` ma po jednym wpisie na plik, a nazwy z prefiksem nie występują; bez pokazanego przypadku
  - `[low]` `[patch]` Edge 9 — wyrażenie ścieżki dysku łapie `s:/` z `https://...` i daje `http<path>` w `detail` — dodany `(?<![A-Za-z])`; test w R4-K12 (adres i dwie ścieżki)
  - `[low]` `[reject]` Edge 10 — `copy-left` zmienia `could-not-run` w `error` — decyzja (auto) z Design Notes tej pracy: kopia zalogowanego profilu na dysku jest błędem, a nie powodem `could-not-run`; opisane w Implementation Notes
  - `[medium]` `[patch]` VG 1 — brak testu, że pierwszy odczyt idzie po `Page.loadEventFired` (usunięcie pętli czekania zostawiało testy zielone) — nowy test z opóźnionym zdarzeniem (serwer daje powłokę strony do czasu zdarzenia) i przypadek ujemny bez zdarzenia; sprawdzone mutacją (pętla usunięta → czerwień)
  - `[medium]` `[patch]` VG 2 — `readFacts` (odmowy z prawdziwych kontroli) bez testu: `=== '0'` zamiast `!== '0'` albo brak `profileHeld` zostawiały testy zielone — `readFacts(context, deps)` wyeksportowane z szwem `deps`, test sprawdza każdy fakt i argumenty; mutacje (`=== '0'`, argument `profileHeld`) dają czerwień
  - `[low]` `[reject]` VG other — twierdzenie DW-529 (strona startowa kończy bieg bez zapisu) nie ma własnego testu — ta sama ścieżka kodu co test R6-K11 (`left-allowed-paths`), który sprawdza też kod, `close()` i `detail`
  - `[false]` `[reject]` IA 1 — `not-under-runner` wdrożone tu, choć opis biletu zostawia je wpisowi 7 — decyzja (auto) etapu planu i Ticket Leada (6.13 jest na `master`; AGENTS.md: sonda Node bez skryptu biegu odmawia)
  - `[false]` `[reject]` IA 2 — wynik ma powody poza `limit`, `no-session`, `no-profile` — powody `could-not-run` to słowa listy AD-22; `error` ma własne powody narzędzia, jak `assess`
  - `[false]` `[reject]` IA 3 — sprawdzenie oczekiwanego ekranu (DW-528) nie stoi w tekście biletu — DW-528 ma właściciela w tym wpisie i brief Ticket Leada każe je naprawić
  - `[false]` `[reject]` IA 4 — pliki poza listą „Pliki:” (`drift-probe-screens.*`, `deferred-work.md`) — brief Ticket Leada (2026-12-22 (auto)) wprost to dopuszcza i każe zapisać w planie
  - `[low]` `[reject]` IA 5 — test R6-K14 zależy od `web/node_modules` (jsdom) — jak test 7.1 (`drift-probe-assess.test.mjs`); `## Verification` planu ma `npm ci` przed testem
  - `[false]` `[reject]` IA 6 — `dumpDir` to lokalna ścieżka z katalogiem użytkownika w JSON — Design Notes: `dumpDir` ma trafić do oceny 7.1; „bez adresów” dotyczy adresów stron, nie ścieżki dysku
  - `[false]` `[reject]` IA 7 — pliki `stop-`/`unexpected-` zamiast nazw z `screens.json` — decyzja planu (DW-529, DW-530): ocena czyta tylko nazwy z `screens.json`, więc strona zatrzymania nie może pod nimi leżeć
  - `[low]` `[reject]` IA 8 — odmowy wejścia biegną przed `checkPlan` w `main` — niezależne awarie; każda kończy się wynikiem bez Edge, a `capture` ma własny przypadek R6-K2
  - `[low]` `[reject]` IA 9 — brak testu biegu na ośmiu katalogach i brak szpiega na `close()` — osiem katalogów daje siedem w teście `pruneDumps`, bieg na siedmiu daje siedem; skutki `close()` (`killTree`, pusty `tempRoot`) są sprawdzone w K1, K3, K11, K12
  - `[false]` `[reject]` IA 10 — „AST/grep” w bilecie to w teście sprawdzenie tekstu po zdjęciu komentarzy — bilet dopuszcza `grep`
- patches applied: 8 findings in 7 changes (Blind 1 and Edge 1 share one change); followup: patched medium entries 4 (Blind 1 and Edge 1 in one entry, Edge 4, VG 1, VG 2)
- deferred: DW-NEW-7.5-1 (Blind 8, Edge 6)


## Independent review

Przegląd niezależny (`bmad-review`, pełny, soczewki: adversarial, edge-case-hunter z planem jako `claims`, verification-gap; structure i prose nie biegły: treść to diff kodu), 2026-12-22 (auto), ran on ALDER (board `B760 Pro RS/D4`). Diff gałęzi `ticket/7.5-przechwytywanie-ekranow-sondy-na-kopii-profilu` względem bazy `4b13ea954e25b0dc2dd12511a4eccb0830882034`, kod na `f25de567`. Sesja „Review 7.5” (`1064df36-89b2-496d-b00a-50b1d4b3151a`). 28 ustaleń: adversarial 15 (A1–A15), edge-case 9 (E1–E9), verification-gap 4 (V1–V4). Nakładanie: A10 i E9 (werdykt nadpisany po biegu), A14 i E8 (nieaktualne Design Notes), A1 i E7 (retencja), A6 i A7 (kopia profilu).

**Triage:**
- `[patch]` A10 — naruszenie listy po kroku, który dał `could-not-run`, zmieniało `limit` w `error left-allowed-paths` — `capture` sprawdza `cdp.violation` po `runSteps` tylko przy `captured`. Test „a violation after a could-not-run step keeps the reason limit”.
- `[patch]` E9 — `copy-left` gubił powód `could-not-run` — wynik dalej `error copy-left` (decyzja dev, Edge 10), ale `detail` zachowuje `could-not-run <powód>: <detail>`. Test „a copy that stays after a could-not-run run”.
- `[patch]` E2 — strona błędu Edge (`chrome-error://chromewebdata/`) dawała `left-allowed-paths` z pustą ścieżką — teraz `error navigate-failed`. E3 — adres bez ścieżki WWW (`about:`, `data:`) w `detail` pokazuje tylko schemat (bez treści adresu `data:`). Test „the error page of Edge is error navigate-failed”.
- `[patch]` A3 — `checkPlan` przepuszczał wieloznacznik pokrywający `/watch` (`/*`, `/pl/*`) — nowa reguła C1. Test „a wildcard allowed path that covers /watch is bad-plan”.
- `[patch]` E5 — nieudane sprawdzenie procesu MediaStation (`powershell` z kodem różnym od 0 albo bez liczby) dawało co noc fałszywe `busy` — teraz wyjątek, wynik `error internal`. Test „a process check that could not run is an error of the tool”.
- `[patch]` E6 — po nieudanym `mkdirSync(raw)` pusty katalog `<stamp>` zostawał i zajmował miejsce retencji — usuwany, tylko gdy ten bieg go zrobił (istniejący katalog nietknięty, test K13 „same second” dalej zielony). Bez osobnego testu: błąd `mkdirSync` drugiego poziomu nie ma szwu.
- `[patch]` E4 — komentarz `readFacts` mówił o tych samych sprawdzeniach co `refuseOnBlocks`; brak Edge to świadomie `error open-failed` — komentarz poprawiony.
- `[patch]` A8 — strażnik źródła nie widział importów z `netflix-probe-common.mjs` (np. `powershell`) — nowy test: stała lista importów i jedno wywołanie `powershell` z jednym skryptem.
- `[patch]` V1 — reset czekania na `Page.loadEventFired` na każdym kroku nie miał testu — test dwóch kroków z opóźnionym zdarzeniem ładowania.
- `[patch]` V2 — brak testu `error no-card` — test strony `/browse` bez karty.
- `[patch]` V3 — brak testu startu narzędzia jako skryptu (kod wyjścia, jedna linia JSON) — test `spawnSync` poza skryptem biegu: kod 2 `not-under-runner`; zły argument: kod 1.
- `[patch]` V4 — tytuł testu obiecywał sprawdzenie nazw plików — tytuł poprawiony.
- `[patch]` A14, E8 — Design Notes: `LIMITS_MS.call` (stała 15 s, nie reszta terminu ekranu), najgorszy czas kroku i biegu, `pruneDumps(root, 7, <stamp>)`, krok 8 z nowymi regułami, przykład `bytes` bez zer.
- `[patch]` A12 — DW-536 miał właściciela 7.5, którego naprawa leży w `tools/cdp.mjs` i `tools/netflix-probe-common.mjs` (poza zakresem 7.5) — właściciel `backlog`, linia `Update` z powodem.
- `[defer]` A6, A7 — kopia zalogowanego profilu zostaje po zabiciu Node przez limit skryptu biegu albo po `copy-left`, i nic jej potem nie sprząta — DW-NEW-7.5-2 (naprawa w `tools/cdp.mjs`, którego ten bilet nie zmienia, i limit czasu w 7.7).
- `[defer]` A1, E7 — retencja liczy też katalogi nieudanych biegów; błąd usuwania jest cichy — DW-NEW-7.5-3 (znaczenie „7 ostatnich surowych zrzutów” w AD-23 rozstrzyga jego właściciel; bilet, verify 3, liczy katalogi).
- `[defer]` A2, A5, A15 — kontrakt wyniku dla 7.7: kody wyjścia przechwytywania (2 `could-not-run`, 1 `error`) i oceny 7.1 (1 `drift`, 2 `error`) różne; `browseCaptured` a „weszła na `/browse`” z AD-23; pełna ścieżka `dumpDir` na stdout — DW-NEW-7.5-4 (owner 7.7; kody 0/2/1 nakazuje bilet 7.5).
- `[defer]` A4, A11 — kroki `modal` i `title` przyjmują zwykłe `/browse`; jeden termin na ładowanie i ustalanie — DW-NEW-7.5-5 (znaczniki okna i strony tytułu wymagają prawdziwych zrzutów; żywe checki wyłączone).
- `[reject]` A9 — `env` z `main` nie trafia do `lockHolder` — w prawdziwym biegu `env` to `process.env`, więc fakty są spójne; jedyny inny `env` dają testy, które podają `facts`. Zmiana `lockHolder` dotyczy `tools/netflix-probe-common.mjs`, którego bilet nie zmienia.
- `[reject]` A13 — `DW-NEW-7.5-1` nie jest numerem `DW-<n>` — placeholder nakazuje reguła DW briefu; numer nadaje Epic Lead przy scaleniu.
- `[reject]` E1 — śmierć Edge w środku kroku daje `read-failed` po 30 s, nie osobny powód — wynik to dalej `error` z `detail` błędu gniazda; 30 s w nocnym biegu nie szkodzi; klient nie daje dziś zdarzenia zamknięcia bez zmiany `tools/cdp.mjs`.

Nowe wpisy DW: DW-NEW-7.5-2, DW-NEW-7.5-3, DW-NEW-7.5-4, DW-NEW-7.5-5 w `_bmad-output/initiative-mediastation-mvp/deferred-work.md`. Commit poprawek: `7b6b75a5`.

## Design Notes

**Kolejność biegu** (`main` → `capture`):
1. `entryRefusal(facts)` (czysta; pierwsza reguła wygrywa): `runnerRefusal` → `not-under-runner`; `lockHolder() !== null` → `lock`; proces `MediaStation` działa → `busy`; brak `sourceProfile` → `no-profile`; `profileHeld(sourceProfile)` → `busy`. Odmowa = `could-not-run`, kod 2, bez katalogu i bez Edge. `--manual` przechodzi tylko do `runnerRefusal` (AD-21: dla człowieka). Decyzja (2026-12-22 (auto)): odmowa `not-under-runner` wchodzi już tu, bo 6.13 jest na `master` (AGENTS.md: sonda Node bez skryptu biegu odmawia); opis wpisu odkładał ją do 7.7 tylko dlatego, że 6.13 nie istniało przy cięciu.
2. `capture` sprawdza sam istnienie `source` (szew; domyślnie `sourceProfile`) przed wszystkim innym: brak → `could-not-run no-profile` bez katalogu i bez `open` (R6-K6). `checkPlan(plan)`: każda ścieżka kroku i każda pozycja `allowedPaths` bez `/watch` (po prefiksie języka), nazwa pliku według `FILE_NAME` (`^[A-Za-z0-9][A-Za-z0-9._-]*\.html$`); inaczej `error bad-plan` przed katalogiem i przed Edge.
3. Katalog `<root>\<stamp>\raw\` (`mkdirSync` bez `recursive` dla `<stamp>`: istniejący to `error`), potem `pruneDumps(root, 7, <stamp>)` (best effort; katalog biegu zajmuje jedno z 7 miejsc; Implementation Notes). `<stamp>` = czas UTC `YYYYMMDDTHHMMSSZ` z szwu `now`; sortowanie po nazwie = po czasie. Decyzja (auto): `<data>` z opisu to ten znacznik czasu, bo dwa biegi jednego dnia (ręczny i nocny) nie mogą pisać do jednego katalogu. `pruneDumps` liczy tylko katalogi o nazwie `^\d{8}T\d{6}Z$`.
4. `openServiceProfile({ mode: 'account-read', options: { origin: BASE, allowedPaths }, source, launcher, limits, tempRoot })`, potem `Page.enable`.
5. Kroki w `captureOrder(steps)`: kolejność planu, a kroki `profiles` na końcu (decyzja (auto), DW-528: brama otwarta na `/ProfilesGate` nie wpływa na wcześniejsze kroki). Plan repo daje `browse`, `modal`, `search`, `title`, `profiles`.
6. Dla kroku: adres z `resolveStepUrl` (`browseHtml` = ostatni zapisany `/browse`; brak karty → `error no-card`); `Page.navigate` (`errorText` w odpowiedzi → `error navigate-failed`); czekanie na `Page.loadEventFired` do terminu ekranu; potem odczyt co `poll` ms: `DOM.getDocument({ depth: 1 })`, węzeł `HTML` z `root.children` (bez niego `root`), `DOM.getOuterHTML({ nodeId })`; dwa równe odczyty z rzędu = `settled: true`; termin ekranu = ostatni odczyt, `settled: false`. Adres strony do `classifyPage` = ostatni `Page.frameNavigated` głównej ramki (bez `sessionId`, bez `parentId`), inaczej adres kroku.
7. `stepVerdict`: `limit`/`account-in-use` → `could-not-run limit`; `no-session` → `could-not-run no-session` (oba zapisują stronę jako `stop-<plik>`, nie pod nazwą z `screens.json`); `other` → `error unexpected-page` (zapis `unexpected-<plik>`); `ok` z krokiem `profiles` wymaga `gate`; `ok` z innym krokiem wymaga `member && !gate`; inaczej `error unexpected-screen` (zapis `unexpected-<plik>`). Tylko `ok` zgodne z krokiem zapisuje `<plik>`. `browseCaptured` = krok `browse` zapisany.
8. `finally`: `close()`; `false` (kopia została) zmienia `captured` i `could-not-run` w `error copy-left` (przy `could-not-run` `detail` zachowuje jego powód). `cdp.violation` → `error left-allowed-paths` (strona błędu Edge `chrome-error:` → `error navigate-failed`); naruszenie po kroku, który dał `could-not-run` albo `error`, nie zmienia jego powodu. Każdy inny wyjątek → `error` z powodem (`open-failed`, `navigate-failed`, `internal`) i `detail` przez `safeText`.

Domyślne limity: `LIMITS_MS = { screen: 30_000, poll: 500, call: 15_000 }`; `limits` helpera bez zmian (30 s). Każde `send` ma `timeoutMs` równe `LIMITS_MS.call` (stała, nie reszta terminu ekranu: Implementation Notes). Najgorszy czas kroku to więc termin ekranu plus dwa odczyty po `call` (ok. 60 s), a biegu pięciu kroków ok. 5 min plus otwarcie Edge (60 s). (Aktualizacja przeglądu niezależnego 2026-12-22.)

**Wynik** (jeden obiekt; adresów, tytułów i nazw profili brak; `dumpDir` to lokalna ścieżka katalogu `raw`, którą 7.7 poda ocenie 7.1):

```json
{ "result": "captured", "reason": null, "detail": null, "browseCaptured": true,
  "dumpDir": "C:\\...\\MediaStation\\drift-probe\\20261222T020000Z\\raw",
  "screens": [{ "screen": "browse", "file": "browse.html", "page": "ok", "settled": true, "bytes": 51234 }],
  "counts": { "planned": 5, "captured": 5 }, "dropped": [] }
```

**Szwy** (`main(argv, deps)` i `capture(options)`): `facts` (fakty odmów), `open` (domyślnie `openServiceProfile`), `launcher`, `source`, `edgePath`, `tempRoot`, `root` (korzeń zrzutów, domyślnie `join(dataRoot, 'drift-probe')`), `plan`, `now`, `limits`, `out`. Test woła `main` z fałszywymi faktami i `capture` z prawdziwym `openServiceProfile`, `edgePath: process.execPath` i `fakeLauncher`.

**Fałszywy serwer w teście:** kopia mechaniki z `cdp.test.mjs` (HTTP `/json/list` z celem `about:blank`, upgrade WS, ramki tekstowe), z funkcją `respond(command)`: `Page.navigate` → odpowiedź, potem `Page.frameNavigated { frame: { id: 'F1', url } }` i `Page.loadEventFired`; `DOM.getDocument` → `{ root: { nodeId: 1, nodeName: '#document', children: [{ nodeId: 2, nodeName: 'HTML' }] } }`; `DOM.getOuterHTML` → HTML strony dla ścieżki ostatniej nawigacji. Kopia, nie wspólny moduł: `cdp.test.mjs` zostaje bez zmian, a pomocnik w `tools/` bez `.test` nie jest testem bramki; zysk ze wspólnego modułu jest mniejszy niż zmiana pliku testu 7.2.

**Strażnik źródła (R4-K15):** funkcja testu `sourceViolations(text)` na tekście bez komentarzy (`//…`, `/*…*/`): wzorce `--kiosk`, `--mute-audio`, `--remote-debugging-port`, `--user-data-dir`, `--disable-features`, `--no-first-run`, `WebSocket`, `new Cdp`, `Cdp.open`, `spawn(`, `Runtime.`, `Input.`; plus import `openServiceProfile` z `./cdp.mjs`.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (gdy brak `web/node_modules`) -- expected: exit 0; jsdom dla R6-K14.
- `node --test tools/drift-probe-capture.test.mjs` (pełne wyjście do `%TEMP%\mediastation-briefs\7.5-dev-test-<k>.log`) -- expected: exit 0, każdy wiersz macierzy ma test, 0 `skip`/`todo`.
- `node --test tools/drift-probe-screens.test.mjs` -- expected: exit 0 (stare testy i `screenMarkers`).
- `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-capture.d.mts tools/drift-probe-screens.d.mts` -- expected: exit 0.
- `git status --short` po testach -- expected: tylko pliki tego ticketu; żaden plik w `web/page/drivers/netflix/fixtures/`.
- `tools/run-gates.ps1` w tle, limit czasu ≥ 45 min -- expected: `GATE PASS`, `MAP ... gap=<n>` bez wzrostu `gap` (dziś `gap=0`), `RUNNER node passed` większe niż przed gałęzią o liczbę nowych testów. Bramka biegnie `dotnet test --filter "Category!=Desktop"` i `check-checks-module.ps1 -NoDesktop`.

**Live (not-applicable: live checks off):** każda pozycja to `not-applicable`, powód `live checks off`.
- Pod `tools/live-run.ps1 -Trigger probe` (po 7.7, `live_run = true`) na kopii zalogowanego profilu narzędzie zapisuje 5 plików w `%LOCALAPPDATA%\MediaStation\drift-probe\<stamp>\raw\` i daje `captured`, kod 0. — not-applicable, live checks off
- Na prawdziwym Edge `Page.loadEventFired` przychodzi po `Page.navigate`, a `DOM.getOuterHTML` węzła `HTML` daje cały dokument; `settled` na stronach Netflixa (billboard ze zwiastunem może nie dać stanu stabilnego w 30 s). — not-applicable, live checks off
- Kopia profilu na `/browse` nie pokazuje bramy profili (inaczej `error unexpected-screen` co noc); `/ProfilesGate` na końcu nie zmienia wyboru profilu w koncie. — not-applicable, live checks off
- Netflix nie przekierowuje zalogowanych tras na ścieżkę z prefiksem języka (`/pl/browse`); taki adres to `left-allowed-paths`. — not-applicable, live checks off
- Prawdziwy `limit`, „konto w użyciu” i wylogowane wejście dają `could-not-run` z powodem `limit` i `no-session`; strona `stop-<plik>` daje znacznik dla DW-529 i DW-530. — not-applicable, live checks off
- Edge i kopia profilu znikają po prawdziwym biegu i po zatrzymaniu przez limit skryptu biegu. — not-applicable, live checks off

**Record (dev, ALDER, kod z commita `f25de567`; gałąź `ticket/7.5-przechwytywanie-ekranow-sondy-na-kopii-profilu`):**
- `npm ci` i `npm run contracts` w `web/`: nie osobno; `web/node_modules` był, a bramka biegnie oba kroki (`npm-ci` PASS 3.5 s, `npm-contracts` PASS 4.0 s).
- `node --test tools/drift-probe-capture.test.mjs`: exit 0, 25 testów pass, 0 fail, 0 skipped, 0 todo na commicie `8698fffe` (log `%TEMP%\mediastation-briefs\7.5-dev-test-1.log`); po poprawkach przeglądu na `f25de567`: exit 0, 29 testów pass, 0 fail (log `%TEMP%\mediastation-briefs\7.5-dev-test-2.log`). Czerwonych testów: brak.
- `node --test tools/drift-probe-screens.test.mjs`: exit 0, 29 testów pass, 0 fail, 0 skipped (log `%TEMP%\mediastation-briefs\7.5-dev-test-3.log`), `f25de567`.
- `node web/node_modules/typescript/bin/tsc --noEmit --strict tools/drift-probe-capture.d.mts tools/drift-probe-screens.d.mts`: exit 0, `f25de567`.
- `git status --short` po testach: czysty (poza plikami tego ticketu); żaden plik w `web/page/drivers/netflix/fixtures/`.
- Mutacje (ręczne, na kopii kodu, cofnięte): usunięcie `captureOrder` (2 czerwone), `expected = true` w `stepVerdict` (3), `gone = true` zamiast `close()` (6), brak `pruneDumps` (1), usunięcie czekania na `Page.loadEventFired` (1), `=== '0'` w `readFacts` (1), zły argument `profileHeld` (1), brak `(?<![A-Za-z])` w `safeDetail` (1).
- `pwsh -NoProfile -File tools/run-gates.ps1` (w tle, limit 90 min, log `%TEMP%\mediastation-briefs\7.5-dev-gate.log`), `f25de567`: exit 0, ostatnia linia logu `GATE PASS`, 4300 s razem z czekaniem na mutex (kroki ok. 2330 s). `DOTNET passed=6441 failed=0 skipped=0 desktopExcluded=110`, `RUNNER node passed=338 failed=0 skipped=0` (`dotnet 3813`, `vitest 2476`, `vitest-edge 112`, `selftest 5334`, `check 1836 skipped=16`), `MAP covered=33 live-only=252 gap=0` (bez wzrostu `gap`), `CHECKS runs=14 failed=0`.
- Macierz: każdy wiersz R6-K1…R4-K15 ma test w `tools/drift-probe-capture.test.mjs` (K1, K2, K3, K4, K5 ×2, K6, K7 ×2, K8 ×3, K9, K10, K11 ×2, K12 ×3, K13 ×3, K14, K15), wszystkie uruchomione i zielone w `7.5-dev-test-2.log` oraz w kroku `selftests` bramki.

Pozycje żywe (`Live (not-applicable: live checks off)`): wszystkie sześć powyżej jest `not-applicable`, powód `live checks off`.
## Auto Run Result

Status: built

Etap dev (`bmad-build-auto`, route `full`), ran on ALDER (board `B760 Pro RS/D4`), baza `4b13ea954e25b0dc2dd12511a4eccb0830882034`, kod na `f25de567`. Bramka `GATE PASS`, `MAP ... gap=0`.

**Zmiana:** nowe narzędzie `tools/drift-probe-capture.mjs`: odmowy przed startem (`not-under-runner`, `lock`, `busy`, `no-profile`), Edge tylko przez `openServiceProfile` w trybie `account-read`, dla każdego kroku planu `Page.navigate`, czekanie na `Page.loadEventFired`, odczyt `DOM.getOuterHTML` do stanu stabilnego, `classifyPage` i sprawdzenie oczekiwanego ekranu (`stepVerdict` z `screenMarkers`, krok `profiles` ostatni: DW-528), zapis surowego HTML poza repo (`stop-<plik>`, `unexpected-<plik>` dla stron zatrzymania), retencja 7 katalogów, wynik JSON i kody 0/2/1.

**Pliki:**
- `tools/drift-probe-capture.mjs` (+ `.d.mts`, `.test.mjs`): narzędzie, typy, 29 testów na fałszywym serwerze CDP i `fakeLauncher`.
- `tools/drift-probe-screens.mjs` (+ `.d.mts`, `.test.mjs`): nowy eksport `screenMarkers`; `classifyPage` bez zmiany zachowania.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md`: DW-528 `done`, aktualizacje DW-529 i DW-530, nowy wpis DW-NEW-7.5-1.
- ten plan.

**Przegląd (thorough, 4 soczewki, 34 ustalenia):** high 0, medium 5, low 18, false 9, maybe-false 2. Poprawki: 8 ustaleń w 7 zmianach (ścieżka w `detail` naruszenia listy i opis DW-529; retencja best effort; szew `readFacts` z testem; test czekania na `Page.loadEventFired`; `safeDetail` z `(?<![A-Za-z])`; komentarz i strażnik źródła; newline i `assert.equal` w teście ekranów). Odroczone: DW-NEW-7.5-1 (brama `/ProfilesGate` jako ostatni krok na koncie z jednym profilem; ocena strony bez stanu stabilnego), oba `maybe-false`, medium (unverified). Odrzucone ustalenia i ich powody są w `## Review Triage Log` (m.in. retencja na starcie zgodna z biletem, brak `loaderId`, decyzje z briefu Ticket Leada).

**Follow-up review recommendation:** `true`. Cztery wpisy medium poprawione w tej rundzie (przejście poza listę, retencja, `readFacts`, test czekania), a po poprawkach nie biegła druga runda soczewek. Niezweryfikowane ryzyko: `detail` naruszenia listy i `readFacts` z szwem `deps` zmienione po przeglądzie; bramka i mutacje je pokrywają, ale nikt niezależny ich nie czytał. Poprawione wpisy: medium 4, high 0.

**Weryfikacja:** zapis poleceń, kodów wyjścia i commitów jest w `## Verification` (Record). Pozycje żywe: `not-applicable`, `live checks off`.

**Ryzyka resztkowe:** założenia o prawdziwych stronach Netflixa (DW-NEW-7.5-1; DW-529 i DW-530 po pierwszym żywym biegu); strona startowa po wylogowaniu kończy bieg `error left-allowed-paths` bez zapisu strony (klient nie pozwala jej odczytać). Wszystkie zadania `## Tasks & Acceptance` są wykonane.