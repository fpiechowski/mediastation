---
title: 'Dwa przypadki L3 netflix-detail są czerwone na ALDER po restarcie'
type: bugfix
ticket: '26'
created: '2026-12-11'
status: ready-for-dev
baseline_revision: '28d321968334fe5e7c448d3008c786e5c9359b8d'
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

**Problem:** Harness L3 ma ukryty wyścig. Link arkusza `layout.css` stoi przed `<body`, a arkusz przychodzi przez `Fetch` (droga przez proces Node). Parser nie czeka na arkusz, więc runtime czasem widzi modal bez układu. Wtedy pusty `<a data-uia="play-button">` ma szerokość 0, `focus.enter` uznaje go za niewidoczny, a pierścień staje na `add-to-my-list`. Po restarcie ALDER czas odpowiedzi arkusza częściej przekracza okno sprawdzenia ekranu (100 ms), więc 2 z 106 przypadków `npm run test:edge` są czerwone, za każdym razem inne.

**Approach:** Naprawa u źródła, w harnessie: `withLayoutLink` dodaje za linkiem niepusty skrypt inline. Według HTML parser czeka na arkusz, zanim wykona taki skrypt, więc `body` fixture'u wchodzi do dokumentu dopiero z układem. Driver i asercje zostają bez zmian. Nowy przypadek harnessu jest czerwony, gdy `body` wchodzi przed arkuszem.

## Boundaries & Constraints

**Always:**
- Maszyna: ALDER (`ALDER`, `B760 Pro RS/D4`, Windows 10.0.26300.10251), sprawdzone 2026-12-11. Live checks off, verification stage off.
- Arkusz dalej przychodzi przez `Fetch` pod `<origin>/__ms-l3/layout.css` jako `Stylesheet` z decyzją `fulfill` (`harness.edge.test.ts:52-56`, `:185-186`, `netflix.edge.test.ts:99-100`). Bez arkusza (folder bez `layout.css`) żądanie dalej pada (`fail`), a strona się ładuje (`netflix.edge.test.ts:104-116`).
- Skrypt za linkiem: inline, bez `src`, z niepustym tekstem (pusty skrypt nie blokuje parsera: HTML „prepare the script element” kończy się przed sprawdzeniem arkusza), bez atrybutu `data-uia` (`harness.edge.test.ts:48-50` liczy `[data-uia]`).
- W każdym poleceniu, które uruchamia `test:edge`, `vitest` z plikami `*.edge.test.ts`, `node --test` albo bramkę, najpierw usuń `__COMPAT_LAYER` (PowerShell `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue;`).
- Pełne wyjście każdego pełnego biegu testów zapisz do `%TEMP%\mediastation-briefs\4.26-dev-test-<k>.log`; w planie zapisz ścieżkę i nazwę każdego czerwonego testu.
- Pliki CRLF edytuj narzędziem PowerShell albo skryptem w pliku; po każdej edycji `git diff --stat` i sprawdzenie, że zmieniły się tylko twoje linie.

**Never:**
- Zmiana asercji w `netflix-detail.edge.test.ts` albo `netflix-cases.ts`, pominięcie przypadku, `retry`, stały czas oczekiwania jako warunek (DW-463).
- Zmiana drivera (`web/page/drivers/netflix/driver.ts`), runtime (`web/page/runtime/focus.ts`, `screen.ts`), fixture'ów i `layout.css`: przyczyna leży w harnessie, nie w driverze.
- Arkusz jako `<style>` zamiast `<link>` przez `Fetch` (zmienia kontrakt AD-19 i 4 testy żądań).
- Zmiany w `openFixture` poza wywołaniem `withLayoutLink`, w `openShell` i w starcie Edge: tam pracują 4.23 (metryki po `openShell`, pliki otwarte) i 4.25 (`__COMPAT_LAYER`).
- Praca DW-410 (budżet i limity bramki), zmiany w architekturze (brak zdania w AD-19 idzie pod `Open`), scalanie gałęzi.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Arkusz przychodzi późno | `modal.html`, odpowiedź `Fetch` na `layout.css` po 100–450 ms | pierwszy węzeł `body` wchodzi po załadowaniu arkusza; pierścień bez klawisza na `play-button` | brak |
| Brak arkusza | `fixturesDir` bez `layout.css` | żądanie `Stylesheet` `fail`, parser idzie dalej po błędzie arkusza, strona się ładuje (sonda: `sheet-error`, potem `DOMContentLoaded`, 3/3) | „is red without the sheet” zostaje czerwony w swoim sensie (karty bez szerokości) |
| Tekst bez `<body` | `withLayoutLink('<p>x</p>', url)` | link i skrypt na początku tekstu | brak |
| Dwa `<body`, wielkie litery | `withLayoutLink('<html><BODY a>x</BODY>', url)` | link i skrypt przed pierwszym `<BODY` | brak |

</intent-contract>

## Code Map

Przyczyna i dowód (ALDER, 2026-12-11, HEAD `28d321968334fe5e7c448d3008c786e5c9359b8d`, Edge 158.0.4370.61):

1. Odtworzenie: `npm run test:edge` na czystym HEAD: 104 passed, 2 failed (`%TEMP%\mediastation-briefs\4.26-plan-test-1.log`): „L3 detail: the modal and watch in one document > opens watch on OK on the play button and returns to the modal with the ring on the play button on Back” i „L3 detail: title.html > handles Back on the title with one click on the close button and no ring, and then reports browse”. Bramka 4.20m2 (`4.20m2-gate\npm-test-edge.log`) miała czerwone dwa inne przypadki tego pliku. Objaw zawsze ten sam: pierścień bez klawisza na `add-to-my-list` (index 1, 40×40), a nie na `play-button`. Inne przypadki przy każdym biegu: to wyścig, nie stały błąd.
2. Pomiar (sonda w stronie przed runtime: czasy `DOMContentLoaded`, `load` arkusza i pierwszego pierścienia, szerokość `play-button` i stan arkusza w tej chwili; tekst sondy: `%TEMP%\mediastation-briefs\4.26-plan-probe.edge.test.ts`, wyniki `4.26-plan-probe-*.json`): 30 otwarć `modal.html` na HEAD: 4 razy pierścień na `add-to-my-list`, i w każdym z tych 4 w chwili pierścienia arkusz nie był załadowany (`play-button` szerokość 0); 26 razy na `play-button`, i w każdym arkusz był załadowany (szerokość 120). `DOMContentLoaded` przyszedł przed arkuszem w 28/30. Odstęp `DOMContentLoaded` → `load` arkusza w czerwonych biegach: 113–450 ms; okno sprawdzenia ekranu: `SCREEN_CHECK_MS` = 100 ms (`web/page/runtime/screen.ts:10`, `:87-99`).
3. Próba deterministyczna: 5 otwarć bez arkusza (`fixturesDir` bez `layout.css`): 5/5 pierścień na `add-to-my-list`.
4. Próba poprawki (zmiana tymczasowa, cofnięta): `withLayoutLink` z `<script>/*probe*/</script>` za linkiem: 30/30 pierścień na `play-button`, arkusz załadowany przed `DOMContentLoaded` w 30/30; bez arkusza 3/3 strona ładuje się (`sheet-error`, potem `DOMContentLoaded`).
4a. Strażnik zachowania (sonda 2: stan arkusza przy pierwszym węźle dodanym w `body`, `modal.html`, `4.26-plan-probe2-*.json`): na HEAD arkusz niezaładowany w 16/20 biegów; z próbną poprawką załadowany w 10/10. Przypadek Edge jest więc pewny z poprawką, a bez niej łapie wyścig w ok. 80% biegów; deterministycznie strukturę pilnuje test jednostkowy `withLayoutLink`.
5. Wniosek: przyczyną jest ukryty wyścig w harnessie (od 4.4: link przez `Fetch`, parser nie czeka). Restart ALDER zmienił czasy (wcześniej arkusz zdążał przed pierwszym sprawdzeniem ekranu). Zmiana buildu Windows .10248 → .10251 nie jest udowodniona i poprawka jej nie potrzebuje. Driver działa zgodnie z kontraktem: element o szerokości 0 nie jest widoczny (`focus.ts:168-172`, `:209`, `:274-279`); na prawdziwym serwisie style są przed modalem.

Pliki:

- `web/page/edge/harness.ts` -- `withLayoutLink` (`:294-299`): dziś wstawia sam `<link rel="stylesheet" href="${sheetUrl}">` przed pierwszym `<body` albo na początku. Woła go tylko `openFixture` (`:629`). Komentarz nagłówka `:13` opisuje arkusz przez `Fetch`. Odpowiedź na żądanie arkusza: `:498-504`. `openShell` nie używa `withLayoutLink` (nie zmieniaj go).
- `web/page/edge/harness.edge.test.ts` -- test jednostkowy `:292-296` („puts the link of the sheet before the first body, in any case, or at the start”) porównuje dokładny tekst: zmień oczekiwanie na link ze skryptem, nazwa przypadku może dostać „and the script that waits for it”. Suita `:42` („L3 harness: the fixture under the origin of the service”), wzór przypadku: `:43-60` (`launchEdge({ tempRoot: newRoot() })`, `fixturesDir: REPO_FIXTURES`, `run.errors`). Sondę dokłada `run.cdp.send('Page.addScriptToEvaluateOnNewDocument', { source })` przed `openFixture` (biegnie przed skryptem runtime; `dropInitScript` zdejmuje tylko skrypt harnessu, `harness.ts:642-646`). Typ klienta: `tools/cdp.d.mts` (`send`, `evaluate`).
- `web/page/edge/netflix-detail.edge.test.ts` -- czerwone przypadki `:135-144`, `:369-398` i (w tym biegu) `:256-287`, `:400-415`; asercja `expectRing` w `web/page/edge/netflix-cases.ts:53-56`. Nie zmieniaj.
- `web/page/drivers/netflix/fixtures/modal.html:56` -- `<a data-uia="play-button" ...></a>` bez tekstu; `layout.css:8` i `:17` dają przyciskom 40 px, a `play-button` 120 px.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md:1083` (AD-19, „Układ fixture'ów”) -- mówi, że harness dokleja `<link>`, ale nie mówi, że arkusz działa, zanim strona zobaczy `body`. Nie zmieniaj (pod `Open`).

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/edge/harness.ts` -- `withLayoutLink`: za linkiem niepusty skrypt inline (np. `<script>/* L3: the parser waits here for the sheet */</script>`), w tym samym miejscu co link; JSDoc funkcji i komentarz nagłówka `:13`: po co skrypt (parser czeka na arkusz, więc runtime nie widzi `body` bez układu; 4.26) -- usuwa wyścig u źródła
- [ ] `web/page/edge/harness.edge.test.ts` -- test `:292-296`: oczekiwany tekst z linkiem i skryptem dla obu wejść -- kontrakt funkcji
- [ ] `web/page/edge/harness.edge.test.ts` -- nowy przypadek w suicie `:42`, np. „parses the body of the fixture only after its sheet applies”: sonda (`Page.addScriptToEvaluateOnNewDocument` przed `openFixture`) zapisuje przy pierwszym węźle dodanym w `body` stan `link.sheet !== null` i szerokość `[data-uia="play-button"]`, jeśli już jest; `openFixture({ driver: 'netflix', file: 'modal.html', fixturesDir: REPO_FIXTURES })`; oczekiwanie: arkusz załadowany w tej chwili, `run.errors` puste. Bez stałego czasu oczekiwania -- strażnik regresji wyścigu
- [ ] próba ujemna nowego przypadku (bez commitu): cofnij tylko zmianę `withLayoutLink`, uruchom nowy przypadek 10 razy, zapisz liczbę czerwonych biegów (pomiar planu: 16/20), przywróć zmianę i uruchom go 10 razy (oczekiwanie: zielony 10/10) -- dowód, że strażnik widzi wyścig
- [ ] ten plan -- komendy, kody wyjścia, commit, liczby `passed`, ścieżki logów i czerwone testy pod `## Verification` i `## Implementation Notes`

**Acceptance Criteria:**
- Given HEAD po zmianie na ALDER, when `npm run test:edge` biegnie trzy razy z rzędu (z `__COMPAT_LAYER` usuniętym w tej samej komendzie), then każdy bieg ma co najmniej 107 passed (106 + nowy przypadek), `failed=0`, `skipped=0`.
- Given HEAD po zmianie, when `netflix-detail.edge.test.ts` biegnie sam pięć razy, then każdy bieg ma 16 passed i 0 failed.
- Given `withLayoutLink` bez skryptu (próba ujemna), when nowy przypadek harnessu biegnie 10 razy, then jest czerwony w co najmniej 7 z 10 biegów; z poprawką jest zielony w 10 z 10.
- Given `git diff 28d321968334fe5e7c448d3008c786e5c9359b8d`, when czytasz zmiany, then zmieniają się tylko `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts` i ten plan; teksty asercji w `netflix-detail.edge.test.ts` i `netflix-cases.ts` są takie same.
- Given bramka po zmianie, when `tools/run-gates.ps1` kończy bieg, then wynik to `GATE PASS`.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Dlaczego skrypt: HTML (i Chromium) wstrzymuje parser przed skryptem inline wstawionym przez parser, dopóki arkusz przed nim się nie załaduje („style sheet that is blocking scripts”). Błąd arkusza też zwalnia parser, więc brak `layout.css` nie wiesza strony (próba 4 w Code Map). `DOMContentLoaded` sam nie czeka na arkusz, a fixture nie ma żadnego skryptu, który by czekał; dlatego `body` wchodził przed układem.
- Dlaczego nie driver: driver decyduje na geometrii strony; w fixture'ze tę geometrię daje tylko `layout.css`. Strona bez układu to stan, którego serwis nie pokazuje, więc to błąd harnessu, nie drivera.
- Dlaczego nie inne drogi: `<style>` z tekstem arkusza zamiast `<link>` zmienia kontrakt AD-19 i cztery asercje żądań; `blocking="render"` nie wstrzymuje parsera ani pomiaru `getBoundingClientRect`; czekanie w teście albo dłuższy `SCREEN_CHECK_MS` tylko zmniejsza szansę wyścigu.
- Konflikt z 4.23: 4.23 zmienia `openFixture` (`setDeviceMetricsOverride` po `openShell`) i `fixture-cases.ts`; ten ticket zmienia tylko `withLayoutLink` (`harness.ts:294-299`), komentarz `:13` i dwa miejsca `harness.edge.test.ts` (`:292-296` i nowy przypadek w suicie `:42`). Kolejność scalania wybiera Lead.

## Verification

Baza (ALDER, 2026-12-11, HEAD `28d321968334fe5e7c448d3008c786e5c9359b8d`, przed zmianą; komendy w `web/`):

| Komenda | Kod | Wynik | Log |
|---|---|---|---|
| `npm ci`, `npm run contracts`, `npm run build:shell` | 0, 0, 0 | — | `%TEMP%\mediastation-briefs\4.26-plan-npm-ci.log`, `4.26-plan-contracts.log`, `4.26-plan-build-shell.log` |
| `npm run test:edge` (pełny, 174 s) | 1 | 9 plików, 104 passed, 2 failed: `netflix-detail.edge.test.ts` „L3 detail: the modal and watch in one document > opens watch on OK on the play button and returns to the modal with the ring on the play button on Back”, „L3 detail: title.html > handles Back on the title with one click on the close button and no ring, and then reports browse”; `EDGE version=158.0.4370.61` | `%TEMP%\mediastation-briefs\4.26-plan-test-1.log` |
| sonda `modal.html` ×30 / bez arkusza ×5 / z poprawką ×30 / z poprawką bez arkusza ×3 | 0 | 4/30 `add-to-my-list` / 5/5 / 0/30 / 3/3 ładuje się | `4.26-plan-probe-normal.json`, `-nosheet.json`, `-fixed.json`, `-fixed-nosheet.json` |

`npm run test:edge` w świeżym worktree potrzebuje wcześniej `npm ci`, `npm run contracts` i `npm run build:shell` (`build:page` robi sam skrypt `test:edge`).

**Commands:**
- `npm run contracts`, potem `npm run typecheck` (w `web/`) -- expected: kod 0 (`tsconfig.edge.json` sprawdza nowy przypadek)
- `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; npm run test:edge` (w `web/`), trzy razy z rzędu, logi `4.26-dev-test-<k>.log` -- expected: kod 0 w każdym biegu, co najmniej 107 passed, 0 failed, 0 skipped
- `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; npx vitest run --config vitest.edge.config.ts page/edge/netflix-detail.edge.test.ts` (w `web/`), pięć razy -- expected: 16 passed, 0 failed w każdym
- próba ujemna: nowy przypadek z `-t "<nazwa>"` 10 razy bez zmiany `withLayoutLink` -- expected: czerwony w co najmniej 7 z 10; z poprawką 10 razy -- expected: zielony 10/10
- `npm test` (w `web/`) -- expected: kod 0, 0 failed (pliki `page/edge` są poza tą konfiguracją, więc liczba `passed` jest taka sama jak przed zmianą)
- `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; node --test tools/*.test.mjs` (w korzeniu) -- expected: kod 0, 0 fail (w tym `l3-mutation.test.mjs`)
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (w korzeniu) -- expected: kod 0, 0 failed
- `Remove-Item Env:\__COMPAT_LAYER -ErrorAction SilentlyContinue; pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.26` -- w tle (`run_in_background`), limit co najmniej 45 min (bieg ok. 1160 s), najwyżej dwa razy w całej budowie -- expected: kod 0, `GATE PASS`, `CHECKS … deferred=0`, `vitest-edge` z co najmniej 107
- `git diff --stat 28d321968334fe5e7c448d3008c786e5c9359b8d` -- expected: tylko `web/page/edge/harness.ts`, `web/page/edge/harness.edge.test.ts` i ten plan; bez zmian końców linii w całych plikach

**Manual checks (if no CLI):**
- `netflix-detail.edge.test.ts` i `netflix-cases.ts`: `git diff` pusty.

Live (not-applicable: live checks off): żadna pozycja tego ticketu nie potrzebuje aplikacji, okna Edge, konta ani żywego checku; headless Edge na fixture'ach w L3 to nie żywy check (AD-18, AD-19).

## Auto Run Result

- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `4.26 full. Halt after planning.`). Ran on ALDER (`ALDER`, `B760 Pro RS/D4`, Windows 10.0.26300.10251), worktree `frosty-tide`, gałąź `ticket/4.26-dwa-przypadki-l3-netflix-detail-czerwone-po`, baza `28d321968334fe5e7c448d3008c786e5c9359b8d` (`git merge-base --is-ancestor` kod 0).
- Route `full` (pinned), risk `medium` (z ticketu; zmiana dotyczy harnessu wszystkich 106 przypadków L3, nie produktu).
- Przyczyna (dowód w Code Map, pkt 1-5): ukryty wyścig w harnessie L3. Arkusz `layout.css` przez `Fetch` przychodzi po `body`, a pierwsze sprawdzenie ekranu (100 ms) czasem widzi modal bez układu; pusty `play-button` ma wtedy szerokość 0, pierścień staje na `add-to-my-list`. Nie błąd drivera. Zmiana buildu Windows nieudowodniona i niepotrzebna do poprawki.
- Poprawka w planie: `withLayoutLink` dodaje za linkiem niepusty skrypt inline, parser czeka na arkusz. Pliki do zmiany: `web/page/edge/harness.ts` (`withLayoutLink`, komentarz `:13`), `web/page/edge/harness.edge.test.ts` (test `:292-296`, nowy przypadek w suicie `:42`). Asercje bez zmian.
- Logi planu: `%TEMP%\mediastation-briefs\4.26-plan-test-1.log` (pełny `npm run test:edge`: 104 passed, 2 failed, nazwy w `## Verification`), sondy `4.26-plan-probe*.json` / `.log`, tekst sondy `4.26-plan-probe.edge.test.ts`. Pliki sond w `web/page/edge/` usunięte, zmiana próbna `harness.ts` cofnięta (`git status` czysty poza planem).
- `followup_review_recommended: false` (ustawia go tylko step-04).
- Open: (1) AD-19 (`architecture-mediastation.md:1083`) nie mówi, że arkusz fixture'u działa, zanim strona zobaczy `body`; zdanie dla architekta. (2) Konflikt plików z 4.23 (`harness.ts`, `harness.edge.test.ts`): inne fragmenty, kolejność scalania wybiera Lead.