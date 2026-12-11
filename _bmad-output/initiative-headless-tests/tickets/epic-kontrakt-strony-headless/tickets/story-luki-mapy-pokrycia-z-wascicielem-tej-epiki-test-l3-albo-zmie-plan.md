---
title: 'Luki mapy pokrycia z właścicielem tej epiki: test L3 albo zmieniony status'
type: chore
ticket: '14'
created: '2026-12-11'
status: built
baseline_revision: 'ae78ce77cb2a37d64323c607c9e6bfe340ecd365'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/tools/coverage-map.schema.md']
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Pozycje z mapy w chwili budowy (verify 1).** Polecenie: `$m = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $m.items | ? { $_.owner -eq 'epic-kontrakt-strony-headless' }` na `ae78ce77…` (ALDER, 2026-12-11). Wynik: 16 pozycji, wszystkie `gap`, lista taka sama jak w opisie ticketu: `check-shell-long-title#all`; `check-netflix-screens#1`, `#2`, `#3`, `#4`, `#5`, `#6`, `#7`, `#8`; `check-netflix-playback#2`, `#5`; `check-netflix-dpad#3`, `#4`, `#5`, `#7`, `#12`. Cała mapa: `covered=2 live-only=252 gap=31`; pozostałe 15 `gap` ma właściciela `epic-luki-mapy`.

**Problem:** Te 16 pozycji ma status `gap`, choć tickety 4.9, 4.10, 4.11, 4.16, 4.17 i 4.18 dodały przypadki L3, które je pokrywają (każdy plan zapisał, którą pozycję zamknął). Done when 6 epiki wymaga, żeby w mapie nie został `gap` z właścicielem tej epiki.

**Approach:** Każda z 16 pozycji dostaje status `covered` z nazwami `vitest-edge:` z inwentarza ostatniej bramki (4.18, `82716bd8…`, ten sam kod testów co baza). Żadna pozycja nie przechodzi na `live-only`: każda ma przypadek L3. Self-test testu mapy dostaje jeden przypadek ujemny dla runnera `vitest-edge`.

## Boundaries & Constraints

**Always:** Zmieniać tylko 16 pozycji z listy wyżej. Pozycja `covered` ma pola w tej kolejności: `id`, `status`, `tests`, `reason`; pola `owner` i `run` znikają. `reason` przy `covered` mówi, co L3 sprawdza i co zostaje w żywym checku (schemat: opcjonalne przy `covered`). Mapa zostaje ASCII, bez BOM, z CRLF i tym samym tekstem pozostałych pozycji (zapis skryptem z kontrolą „parse + zapis = te same bajty”). Nazwy testów biorą się z inwentarza biegu bramki, nie z pamięci. Maszyna: ALDER.

**Never:** Nie zmieniać pozycji innych właścicieli (`epic-luki-mapy`), schematu (`tools/coverage-map.schema.md`), żadnego `tools/check-*.ps1`, `run-gates.ps1`, testów L3, pliku epiki ani `deferred-work.md`. Nie dodawać wpisu DW-410. Bez żywych checków, aplikacji, Edge z oknem i konta Netflix. Bez `dotnet test` bez filtra `Category!=Desktop`. Bez edycji mapy narzędziem Edit ani `sed` (CRLF, AGENTS.md „Known pitfalls”).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Mapa po zmianie, inwentarz bramki | `tools/coverage-map.json` po zmianie; `<LogDir>\inventory` biegu bramki tej gałęzi | `MAP covered=18 live-only=252 gap=15`, `MAPTEST PASS`, kod 0 (5.1 i 7) | brak |
| Nazwa, której nie ma w inwentarzu | kopia mapy, jedna nazwa `vitest-edge:` zmieniona; ten sam inwentarz | `FAIL <id>: the test "vitest-edge:…" is not in the inventory`, `MAPTEST FAIL: 1 problems`, kod 1 | mapa repo bez zmian |
| Self-test, brak nazwy `vitest-edge` | przypadek `inventory-vitest-edge-missing` (fałszywy check, rekord `#x > y` zamiast `#a > b`) | `PASS inventory-vitest-edge-missing`; `SELFTEST PASS: 142 cases` | brak |
| Lista właściciela inna niż w planie | mapa w chwili dev różni się od listy 16 | skrypt `apply-map.mjs` kończy się kodem 3 (`LIST FAIL …`), mapa bez zapisu | dev bierze listę z mapy i dopisuje różnicę do planu; pozycja bez przypadku L3 → `live-only` z powodem i wpis pod `Open` dla Epic Leada |

</intent-contract>

## Code Map

- `tools/coverage-map.json` -- mapa (CRLF, ASCII, wcięcie 2 spacje). Pozycje: `check-shell-long-title#all` (linia 473), `check-netflix-screens#1`–`#8` (1005–1060), `check-netflix-playback#2` (1079), `#5` (1098), `check-netflix-dpad#3` (1135), `#4` (1142), `#5` (1149), `#7` (1162), `#12` (1193). Wzór `covered`: `check-release-package#2` (linia 11). Bez pola `excluded` (czyta je `check-netflix-dpad.ps1:374`, `Get-MapExclusions`): zmiana go nie dotyka.
- `tools/coverage-map.schema.md` -- reguły (bez zmian): `tests` tylko przy `covered`; `owner` tylko przy `gap`; `reason` i `run` wymagane przy `live-only`/`gap`, opcjonalne przy `covered`; forma `vitest-edge:<ścieżka od web/>#<describe > it>`.
- `tools/test-coverage-map.ps1` -- test mapy (ostatni krok bramki `coverage-map`, `run-gates.ps1:195`). Self-test: przypadki inwentarza w linii ok. 1331–1342; `inventory-vitest-missing` (linia 1335) to wzór nowego przypadku; `$edgeName` i `$edgeA` (linie 1216–1219) dają nazwę i rekord `vitest-edge` z `#a > b`. Baza: `SELFTEST PASS: 141 cases`, 16 s (pwsh).
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs:19-22` -- komentarz liczby przypadków i `MinimumCases = 141`; test `The_self_test_of_the_map_test_exits_0_and_prints_SELFTEST_PASS` (5.1 i 7). `WriteInventoryOfTheMap` (linia 177) zna runner `vitest-edge`, więc test na mapie repo przejdzie z nowymi nazwami.
- `web/page/edge/*.edge.test.ts` -- źródło nazw (bez zmian od `82716bd8…`, ostatni commit katalogu).
- `%TEMP%\mediastation-briefs\4.14-probe\apply-map.mjs` i `mapping.json` -- pomocnik poza repo z etapu plan: `node apply-map.mjs <mapa wej.> <mapa wyj.> <mapping.json>`; sprawdza zgodność listy właściciela z mapowaniem (kod 3), round-trip tekstu (kod 2) i ASCII (kod 4). `mapping.json` ma dokładne `tests` i `reason` 16 pozycji (tabela w Design Notes).
- `%TEMP%\mediastation-briefs\4.18-dev-2-gate\inventory\vitest-edge.jsonl` -- inwentarz ostatniej bramki (106 rekordów `PASS`), użyty w sondzie planu.

## Tasks & Acceptance

**Execution:**
- [x] `tools/coverage-map.json` -- powtórzyć polecenie listy z Intent na HEAD; potem `node %TEMP%\mediastation-briefs\4.14-probe\apply-map.mjs tools/coverage-map.json tools/coverage-map.json %TEMP%\mediastation-briefs\4.14-probe\mapping.json` (kod 0, `ROUNDTRIP OK`, `APPLIED 16 items`); `git diff --stat` i `git diff -U0 tools/coverage-map.json` (16 bloków, tylko pozycje z listy) -- zamyka Done when 6 jednym autorem mapy. Gdy plików w `%TEMP%` nie ma: odtworzyć je z Design Notes (ten sam skrypt: zmiana tylko tych pól, zapis `JSON.stringify(…, null, 2)` z CRLF i kontrolą round-trip).
- [x] `tools/test-coverage-map.ps1` -- po linii `inventory-vitest-missing` dodać `@{ Name = 'inventory-vitest-edge-missing'; Text = 'is not in the inventory'; Kind = 'fixture'; Checks = @{ 'check-fake.ps1' = $oneStep }; MapText = (& $oneNameMap $edgeName); Inventory = @{ 'vitest-edge' = $edgeA.Replace('#a > b', '#x > y') }; Code = 1; Fail = @('check-fake#1') }` (jedna linia, CRLF; `git diff --stat` = 1 linia) -- przypadek ujemny verify (3) jako regresja: dziś brak takiego przypadku dla `vitest-edge`.
- [x] `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` -- `MinimumCases = 142`; w komentarzu nad nim „The self-test has 142 cases (…; ticket 4.14: 1 for a vitest-edge name that is not in the inventory)” -- liczba pilnuje, że przypadek nie zniknie.
- [x] Commit kodu i mapy (`git add` po ścieżkach), potem bramka i zapis wyników w `## Verification` -- dowód na tym samym commicie.

**Acceptance Criteria:**
- Given HEAD tej gałęzi po zmianie, when biegnie polecenie listy z Intent, then nie zwraca żadnej pozycji; każda z 16 pozycji ma `status` `covered`, niepuste `tests` (nazwy z tabeli Design Notes), `reason`, i nie ma `owner` ani `run`.
- Given bieg `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.14` na commicie zmiany, when kończy się krok `coverage-map`, then log kroku ma `MAP covered=18 live-only=252 gap=15` i `MAPTEST PASS`, ostatnia linia bramki to `GATE PASS`, a 15 pozycji `gap` ma właściciela `epic-luki-mapy`.
- Given kopia mapy po zmianie z jedną nazwą `vitest-edge:` zmienioną na nieistniejącą i inwentarz tej bramki, when biegnie `pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir <LogDir>\inventory`, then kod 1, linia `FAIL <id>: the test "vitest-edge:…" is not in the inventory` i `MAPTEST FAIL: 1 problems`; mapa repo bez zmian.
- Given self-test testu mapy, when biegnie w 5.1 i w 7 (`-SelfTest`), then `PASS inventory-vitest-edge-missing` i `SELFTEST PASS: 142 cases`, kod 0.
- Given ta sama bramka, when kończą się kroki `npm-test-edge` i `dotnet-test`, then `RUNNER vitest-edge passed=106 failed=0 skipped=0` i `DOTNET … failed=0` (filtr `Category!=Desktop`), w tym `CoverageMapTestScriptTests` zielone.
- Given `git diff --stat ae78ce77cb2a37d64323c607c9e6bfe340ecd365`, when dev kończy, then zmienione są tylko `tools/coverage-map.json`, `tools/test-coverage-map.ps1`, `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` i ten plan.

## Implementation Notes

Maszyna: ALDER. Dev 4.14, 2026-12-11. Brak `_bmad/custom/config.user.toml` w worktree: skopiowany z głównego checkoutu (plik poza gitem), potem `tickets.py find 4.14` zadziałał.

- `tools/coverage-map.json`: `apply-map.mjs` z `mapping.json`: kod 0, `ROUNDTRIP OK`, `APPLIED 16 items; owned before: 16`. Lista właściciela przed zmianą = lista planu (16 pozycji, bez różnicy). `git diff -U0`: 16 bloków, 89+/64-. Po zmianie polecenie listy z Intent nie zwraca nic.
- `tools/test-coverage-map.ps1`: dodany przypadek `inventory-vitest-edge-missing` (jedna linia, po `inventory-vitest-missing`). **Odstępstwo od planu:** pierwszy self-test dał `SELFTEST FAIL: 1 of 142 cases` (`no-inventory-vitest-edge`). Ten przypadek kopiował mapę repo, dopisywał jedną nazwę i zabierał `vitest-edge.jsonl`; po zmianie mapa repo ma 16 pozycji `covered` z nazwami `vitest-edge:`, więc każda z nich też dawała `FAIL` (`unexpected a line of another place`). Plan tego nie przewidział (twierdził: tylko 1 linia). Przypadek jest teraz `fixture` z jedną nazwą (`MapText = (& $oneNameMap $edgeName)`, `RemoveFiles`, `Fail = check-fake#1`), więc nie zależy od liczby pozycji `covered` w mapie repo; ten sam kod ścieżki (brak pliku inwentarza). Dopisany komentarz `Ticket 4.14`. `git diff --stat` `tools/test-coverage-map.ps1` względem bazy: 4 linie dodane, 1 zmieniona. Przypadki `no-inventory-vitest` i `no-inventory-node` zostają `copy` (mapa repo nie ma pozycji z nazwami `vitest:` ani `node:` w `tests`); gdy taka pozycja się pojawi, ten sam błąd da się naprawić tak samo.
- `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs`: `MinimumCases = 142` i komentarz liczby.
- Nie ruszone: schemat, `check-*.ps1`, `run-gates.ps1`, testy L3, plik epiki, `deferred-work.md`, pozycje `epic-luki-mapy`.

## Plan Change Log

- 2026-12-11 (dev): zadanie 2 planu ("1 linia") było za wąskie: oprócz nowego przypadku trzeba było zmienić istniejący `no-inventory-vitest-edge` na `fixture` (wyżej, Implementation Notes). Wprowadzone w kodzie w tym samym przebiegu dev; pierwotny `Never` (nie zmieniać schematu, check-*.ps1, run-gates.ps1) zachowany. Brak pętli `bad_plan`.

## Review Triage Log

### 2026-12-11 — Review pass
- verdicts: 11 findings — high 0, medium 0, low 4, false 7, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind 1: pole `run` zniknęło z pozycji `covered` — to wymaga intent (`run` znika, jak w `check-release-package#2`); `reason` każdej pozycji mówi, co zostaje w żywym checku; bieg bramki: `MAPTEST PASS` (schemat i test mapy przyjmują `covered` bez `run`).
  - `[low]` `[reject]` Blind 2: pozycje `covered` przy części żywej (#4, #5, dpad#4/#5) — decyzja planu (auto) w Design Notes; każdy `reason` nazywa część, która zostaje w żywym checku (#4: tytuł po adresie, DW-229; #5: ikona i wpisana wartość; dpad#5: skrypt karuzeli); brakujące stwierdzenie AD-22 idzie pod `Open`.
  - `[low]` `[reject]` Blind 3: ślady DW-229/94/128/170 i 7.18 zniknęły z `reason` — DW-229 jest w `reason` #4; pozostałe opisywały dawny brak testu L3, nie część żywą; wpisy DW żyją w `deferred-work.md`, a stary tekst jest w git; dopisanie wykracza poza intent (reason = co L3 sprawdza i co zostaje).
  - `[false]` `[reject]` Blind 4: #8 mierzy czas rzeczywisty — `reason` mówi "on the virtual page clock", a część żywa (prawdziwa strona logowania) jest nazwana.
  - `[false]` `[reject]` Blind 5: nazwa testu `shell-long-title` to jedyny dowód — test istnieje (sprawdzony w planie i w inwentarzu bramki, `MAPTEST PASS`); asercje opisuje plan 4.18.
  - `[low]` `[patch]` Blind 6: komentarz `Ticket 4.14` stał nad `no-inventory-vitest`, nie nad przypadkiem, który opisuje — poprawione: komentarz przeniesiony nad `no-inventory-vitest-edge` (commit ``); self-testy po poprawce: pwsh i 5.1 kod 0, `SELFTEST PASS: 142 cases`.
  - `[false]` `[reject]` Blind 7: ręcznie kopiowane nazwy — bramka `coverage-map`: `MAPTEST PASS` na inwentarzu biegu; próba ujemna na kopii z błędną nazwą: kod 1 i `FAIL … is not in the inventory` (Verification, AC 3).
  - `[low]` `[reject]` Blind 8: długa linia komentarza liczby przypadków — taki jest układ od 3.3, dopisanie jednego fragmentu jest zgodne z nim; zmiana układu to refaktor poza ticketem.
  - `[false]` `[reject]` Edge 1: plan twierdził "1 linia" — to prawda o planie, kod jest poprawny; odstępstwo zapisane w Plan Change Log i Implementation Notes (naprawa planu to nie poprawka kodu).
  - `[false]` `[reject]` Edge 2: przypadek `fixture` nie sprawdza mapy repo bez pliku — ten sam kod (`Get-CoverageMapReport` z brakującym `vitest-edge.jsonl`); mapa repo z plikiem jest sprawdzana w kroku `coverage-map` bramki.
  - `[false]` `[reject]` Edge 3: `reason` #6 przesadza z `history.back` — test `opens watch on OK on the play button and returns to the modal …` ustawia `pushState` i `popstate` w jednym dokumencie (`netflix-detail.edge.test.ts:345-352`), a `reason` mówi o tym samym; prawdziwa usługa zostaje w żywym checku.
  - Lens Verification Gap: brak znalezisk; lens Intent Alignment: czytanie R1 (mapa + jeden przypadek ujemny + knock-on `MinimumCases`), bez rozbieżności poza zmianą istniejącego przypadku (opisaną wyżej).
## Design Notes

**Decyzje (2026-12-11 (auto), Plan 4.14, ALDER):**
- Wszystkie 16 pozycji → `covered`, 0 → `live-only`. Każda ma przypadek L3, który jej plan nazwał (4.9: screens #1, #2, #5, #8, dpad #3, #4, #5; 4.10: screens #3, #4, część `modal` #6, dpad #7; 4.16: część `watch` #6; 4.11: screens #7, dpad #12; 4.17: playback #2, #5; 4.18: `check-shell-long-title#all`). Bez `live-only` nie ma powodu do Notes epiki (opis ticketu: Notes tylko dla `live-only`).
- Część żywa kroku (prawdziwa strona serwisu, konto, DRM, skrypt karuzeli i pola wyszukiwania Netflixa, Shell w WebView2) zostaje w żywym checku: krok i tak biegnie, bo te checki mają inne pozycje `live-only` (AD-22, „skrypt ocenia każdy krok … bez względu na status pozycji”). `reason` przy `covered` zapisuje tę część, więc informacja z dawnego `gap` nie znika.
- `run` znika jak w istniejących pozycjach `covered` (`check-release-package#2`, `#3`) i jak AD-22 („`run`: przy pozycji żywej”).
- Przypadek ujemny verify (3): sonda na kopii mapy repo (dowód na prawdziwych nazwach) plus stały przypadek self-testu `inventory-vitest-edge-missing` (dziś tylko `vitest` i `node` mają przypadek „missing”).
- Czas bramki: krok `coverage-map` czyta 25 nazw więcej (ms); self-test testu mapy +1 przypadek (biegnie w `dotnet-test`, < 1 s). Oczekiwany przyrost wobec 4.18 (1163 s, `82716bd8…`): ok. 0 s; dev podaje zmierzony.

**Nazwy testów** (pełny tekst = prefiks + reszta; dokładne JSON w `mapping.json`). Prefiksy: `B` = `vitest-edge:page/edge/netflix-browsing.edge.test.ts#L3 browsing: `, `D` = `…/netflix-detail.edge.test.ts#L3 detail: `, `E` = `…/netflix-errors.edge.test.ts#L3 errors: `, `W` = `…/netflix-watch.edge.test.ts#L3 watch: `, `P` = `…/netflix-playback.edge.test.ts#watch.html: the first pagePlayback from the injected player model > `, `S` = `…/shell-long-title.edge.test.ts#L3 Shell: the long title of a tile in the built Shell > ` (`…` = `vitest-edge:page/edge`).

| Pozycja | `tests` | Ticket |
|---|---|---|
| `check-shell-long-title#all` | S `the long title stays in one line, cut by an ellipsis, as high as the tile with no title` | 4.18 |
| `check-netflix-screens#1` | B `profiles.html > reports the screen profiles as a root screen`; B `profiles.html > puts the ring on the first visible tile with no key` | 4.9 |
| `check-netflix-screens#2` | B `the gate and browse in one document > reports browse in the same document after OK on a tile and puts the ring on a card`; B `browse.html > reports the screen browse as a root screen` | 4.9 |
| `check-netflix-screens#3` | D `modal.html > reports the screen modal as a screen that is not a root screen`; D `modal.html > handles Back on the modal with one click on the close button and no ring, and the page behind it is browse`; D `modal.html > goes back to browse in the same document when the history goes back and the stand-in of the service closes the modal` | 4.10 |
| `check-netflix-screens#4` | D `title.html > reports the screen title under the title address and not as a root screen`; D `title.html > handles Back on the title with one click on the close button and no ring, and then reports browse` | 4.10 |
| `check-netflix-screens#5` | B `search.html > reports the screen search under the search address and not as a root screen`; B `search.html > handles Back on search with one click on the home link and no ring` | 4.9 |
| `check-netflix-screens#6` | D `the modal and watch in one document > opens watch on OK on the play button and returns to the modal with the ring on the play button on Back`; W `watch.html > reports the screen watch under the watch address and not as a root screen` | 4.10, 4.16 |
| `check-netflix-screens#7` | E `error.html > reloads once on a page of a title: a new document with the same screen, the mark taken, the address unchanged`; E `error.html > does not reload on an address that is no page of a title, and keeps the ring on the main action` | 4.11 |
| `check-netflix-screens#8` | B `login.html > reports the screen error as a root screen only after the term of 10 s of the page clock` | 4.9 |
| `check-netflix-playback#2` | P `an episode at the address of the series: the AD-7 fields of the entry of the watch session` | 4.17 |
| `check-netflix-playback#5` | P `a film: kind film and four null fields` | 4.17 |
| `check-netflix-dpad#3` | B `browse.html > puts the ring on a visible card of a row with a paging button on the first key` | 4.9 |
| `check-netflix-dpad#4` | B `browse.html > moves the ring along a row, to the next row, back and from the first row to the header` | 4.9 |
| `check-netflix-dpad#5` | B `browse-progress-row.html > moves the ring one title at a time over a progress row with a real CSS transition and keeps it in the window at rest` | 4.9 |
| `check-netflix-dpad#7` | D `the card and its modal in one document > opens the modal on OK on a card, keeps the ring in it and puts the ring back on the same card on Back` | 4.10 |
| `check-netflix-dpad#12` | E `error.html > after the reload keeps the ring on the main action, takes OK as a click, does not take Back, and does not reload again`; E `error.html > does not reload on an address that is no page of a title, and keeps the ring on the main action` | 4.11 |

**Forma `reason`** (angielski, ASCII, jedno zdanie): „the L3 test(s) check(s) <zachowanie> on the recorded <fixture> in headless Edge; <część żywa> stay(s) in the live check”. Przykład (`check-netflix-dpad#5`): `the L3 test moves the ring one title at a time with a real CSS transition of a stand-in of the carousel on the recorded fixture in headless Edge; the carousel script of the service stays in the live check`.

## Verification

**Commands:**
- `$m = Get-Content tools/coverage-map.json -Raw | ConvertFrom-Json; $m.items | ? { $_.owner -eq 'epic-kontrakt-strony-headless' }` (przed i po zmianie) -- expected: przed 16 pozycji z listy Intent, po 0.
- `node %TEMP%\mediastation-briefs\4.14-probe\apply-map.mjs tools/coverage-map.json tools/coverage-map.json %TEMP%\mediastation-briefs\4.14-probe\mapping.json` -- expected: kod 0, `ROUNDTRIP OK`, `APPLIED 16 items; owned before: 16`.
- `git diff -U0 tools/coverage-map.json | Select-String '^@@'` -- expected: 16 bloków; `git diff --stat` dla `tools/test-coverage-map.ps1` = 1 linia dodana.
- `pwsh -NoProfile -File tools/test-coverage-map.ps1 -SelfTest` i `powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-coverage-map.ps1 -SelfTest` -- expected: kod 0, `PASS inventory-vitest-edge-missing`, `SELFTEST PASS: 142 cases`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.14` (najwyżej dwa pełne biegi bramki w etapie dev; drugi tylko po zmianie kodu albo przy `FAIL gate-mutex`/`gate-logdir`, wtedy nowy `-Ref`) -- expected: `GATE PASS`; w raporcie `MAP covered=18 live-only=252 gap=15`, `RUNNER vitest-edge passed=106 failed=0 skipped=0`, `DOTNET … failed=0` (`dotnet test` tylko z `--filter "Category!=Desktop"`, krok bramki), linia `EDGE`; zapisać czas całej bramki i przyrost wobec 1163 s. Czerwony `MoonlightAppModeLoopTests` (znany pod obciążeniem, DW-434/DW-463): nazwać w planie, nie ukrywać. `npm run test:edge` biegnie w bramce (krok `npm-test-edge` po `npm-contracts`); bez bramki: najpierw `npm run contracts`.
- AC 3 po bramce: kopia mapy z jedną zmienioną nazwą `vitest-edge:` w `%TEMP%`, `pwsh -NoProfile -File tools/test-coverage-map.ps1 -MapPath <kopia> -InventoryDir %TEMP%\mediastation-briefs\4.14-gate\inventory` (folder `-LogDir` z wyjścia bramki) -- expected: kod 1, linia z AC 3.
- `git diff --stat ae78ce77cb2a37d64323c607c9e6bfe340ecd365` -- expected: tylko pliki z ostatniego AC.
- Każdy pełny bieg testów (bramka, `dotnet test`, `npm test`): całe wyjście do `%TEMP%\mediastation-briefs\4.14-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- Żywe biegi `tools/check-shell-long-title.ps1`, `tools/check-netflix-screens.ps1`, `tools/check-netflix-playback.ps1`, `tools/check-netflix-dpad.ps1` (części żywe 16 kroków: konto Netflix, DRM, Shell w WebView2): `not-applicable`, powód `live checks off`. Headless Edge w `npm-test-edge` to L3 (AD-18, AD-19), nie żywy check.

**Record (plan, ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11, commit `ae78ce77cb2a37d64323c607c9e6bfe340ecd365`, bez zmian w repo; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `git merge-base --is-ancestor ae78ce77… HEAD` kod 0; gałąź `ticket/4.14-luki-mapy-pokrycia-z-wlascicielem-tej-epiki`; `git add --refresh -- .` kod 0, drzewo czyste. `tickets.py find 4.14` bez aktywnej inicjatywy w worktree: wywołany z folderem epiki.
- Lista właściciela (polecenie z Intent): 16 pozycji `gap`; mapa `covered=2 live-only=252 gap=31` (`epic-kontrakt-strony-headless=16`, `epic-luki-mapy=15`). Inwentarz `4.18-dev-2-gate` (bramka 4.18 na `82716bd8…`, ostatni commit `web/page/edge`): `vitest-edge.jsonl` 106 rekordów `PASS`; jego log `coverage-map.log`: `MAP covered=2 live-only=252 gap=31`, `MAPTEST PASS`.
- Sonda 1 (`4.14-plan-probe-1.log`): `apply-map.mjs` na kopii mapy w `4.14-probe\coverage-map.json`: kod 0, `ROUNDTRIP OK`, `APPLIED 16 items; owned before: 16`; `test-coverage-map.ps1 -MapPath <kopia> -InventoryDir 4.18-dev-2-gate\inventory`: pwsh kod 0 i 5.1 kod 0, oba `MAP covered=18 live-only=252 gap=15`, `MAPTEST PASS`. `git diff --no-index` kopii: 16 bloków, 89+/64−; `gap` po zmianie: tylko `epic-luki-mapy=15`.
- Sonda 2 (`4.14-plan-probe-2.log`): kopia z nazwą `check-netflix-dpad#5` zmienioną (`… at rest NOPE`): kod 1, `FAIL check-netflix-dpad#5: the test "vitest-edge:…NOPE" is not in the inventory`, `MAPTEST FAIL: 1 problems`.
- Self-test testu mapy przed zmianą (`4.14-plan-selftest-1.log`, pwsh): kod 0, `SELFTEST PASS: 141 cases`, 16 s.
- `dotnet test`, `npm test`, `npm run test:edge` i bramka: nie uruchomione w etapie plan (bez zmian kodu); biegną w etapie dev. Brak plików `4.14-plan-test-<k>.log`. `git status` po sondach czysty.

**Record dev (ran on ALDER, B760 Pro RS/D4, Windows 11 Home, 2026-12-11; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Przed zmianą: lista właściciela = 16 pozycji `gap` (jak w Intent). Po zmianie (commit `3f357848d13d3fa9fddd6e3580bccbd0084a67bc`): polecenie listy nie zwraca nic; `apply-map.mjs` kod 0, `ROUNDTRIP OK`, `APPLIED 16 items; owned before: 16`; `git diff -U0` mapy: 16 bloków.
- Self-test testu mapy, commit `3f357848d13d3fa9fddd6e3580bccbd0084a67bc` (`4.14-dev-selftest-pwsh.log`, `…-ps51.log`): pierwszy bieg czerwony, `SELFTEST FAIL: 1 of 142 cases` (`no-inventory-vitest-edge`, patrz Implementation Notes); po naprawie przypadku pwsh kod 0 i 5.1 kod 0, `SELFTEST PASS: 142 cases`, `PASS inventory-vitest-edge-missing`, `PASS no-inventory-vitest-edge`.
- Bramka bieg 1 (`4.14-dev-test-1.log`, commit `3f357848d13d3fa9fddd6e3580bccbd0084a67bc`): **przerwany przeze mnie** w kroku `selftests` (limit czasu zadania w tle 600 s, mój błąd; kroki `dotnet-test` 143 s, `npm-test-edge` 99 s zielone). Bez wyniku, nie liczy się jako dowód; zużył jeden z dwóch biegów.
- Bramka bieg 2 (`4.14-dev-test-2.log`, `-Ref 4.14`, LogDir `4.14-gate`, commit `3f357848d13d3fa9fddd6e3580bccbd0084a67bc`): kod 0, `GATE PASS`, 1157 s (4.18: 1163 s, przyrost -6 s = szum pomiaru; kroki: `dotnet-test` 134 s, `npm-test-edge` 102 s, `selftests` 483 s, `coverage-map` 6,1 s). `MAP covered=18 live-only=252 gap=15`, `MAPTEST PASS`, `RUNNER vitest-edge passed=106 failed=0 skipped=0`, `DOTNET passed=6367 failed=0 skipped=0 desktopExcluded=110`, `RUNNER dotnet passed=3775 failed=0`, `EDGE version=158.0.4370.61`. Czerwonych testów: brak (`MoonlightAppModeLoopTests` nie padł).
- AC 3 po bramce (`4.14-dev-neg.log`): kopia mapy z `NOPE` w nazwie `check-netflix-dpad#5` + `-InventoryDir 4.14-gate\inventory`: kod 1, `FAIL check-netflix-dpad#5: the test "vitest-edge:…NOPE…" is not in the inventory`, `MAPTEST FAIL: 1 problems`; mapa repo bez zmian.
- Po przeglądzie (poprawka komentarza, commit `0ecb4d40c05315932fad74b0b1131b20350ea4d1`, tylko komentarz w `tools/test-coverage-map.ps1`): self-test pwsh kod 0 i 5.1 kod 0, `SELFTEST PASS: 142 cases` (`4.14-dev-selftest-*-2.log`). Bramka nie biegła drugi raz (trzeci bieg byłby ponad limit; zmiana tylko komentarza po zielonej bramce).
- `dotnet test` i `npm test` poza bramką nie biegły osobno; ich pełne wyjście jest w logach kroków bramki. Żywe checki: `not-applicable`, powód `live checks off`.

## Auto Run Result
- Status: `ready-for-dev` (HALT po planowaniu, zgodnie z wywołaniem `4.14 full. Halt after planning.`). Maszyna: ALDER. Plan spełnia standard „Ready for Development” (sprawdzony po zapisie).
- Brakujące stwierdzenie AD (dla Winstona, bez zmiany architektury): AD-22 mówi „`reason`: przy `live-only` i `gap`” i „`run`: przy pozycji żywej”, ale nie mówi, czy pozycja `covered`, której test L0–L4 pokrywa tylko część kroku (część żywa zostaje w checku), zapisuje tę część w `reason`. Schemat pozwala na `reason` przy `covered`; ten plan go używa (decyzja `(auto)` w Design Notes).

### Dev 4.14 (2026-12-11, ALDER): `built`

- **Zmiana:** 16 pozycji mapy właściciela `epic-kontrakt-strony-headless` `gap` → `covered` (nazwy `vitest-edge:` z inwentarza); 0 `live-only`; mapa `covered=18 live-only=252 gap=15`. Nowy przypadek self-testu `inventory-vitest-edge-missing` (142 przypadki), przypadek `no-inventory-vitest-edge` zmieniony na `fixture`.
- **Pliki:** `tools/coverage-map.json` (16 pozycji), `tools/test-coverage-map.ps1` (nowy przypadek, przypadek zamieniony, komentarze), `tests/MediaStation.Core.Tests/CoverageMapTestScriptTests.cs` (`MinimumCases = 142`), ten plan. Commity: `3f357848d13d3fa9fddd6e3580bccbd0084a67bc`, `0ecb4d40c05315932fad74b0b1131b20350ea4d1`.
- **Przegląd (4 lensy):** patch 1 (komentarz, low), odrzucone 10 (z powodami w Review Triage Log), deferred 0. `followup_review_recommended: false`.
- **Weryfikacja:** bramka `GATE PASS` 1157 s (-6 s wobec 4.18); bieg 1 przerwany przez dev (limit czasu zadania w tle), liczony jako jeden z dwóch.
- **Ryzyko resztkowe:** brak. Epic Lead: `Notes` epiki nie wymaga wpisu (0 `live-only`).
- **Open (dla Epic Leada / Winstona):** brakujące stwierdzenie AD-22 (patrz wyżej) pozostaje. Stary przypadek `no-inventory-vitest` i `no-inventory-node` kopiują mapę repo; ten sam problem wróci, gdy mapa dostanie pozycję `covered` z nazwą `vitest:` lub `node:` (na dziś żadnej).