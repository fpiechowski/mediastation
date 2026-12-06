---
title: 'L3 Netflix: ekran odtwarzania (watch, pasek, panele, podpowiedzi, głośność)'
type: feature
ticket: '16'
created: '2026-12-06'
status: built
baseline_revision: 'a34c8001a0e13d08565232ec7369968975ce6d2b'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Dziewięć fixture'ów `watch*` drivera Netflixa (wszystkie poza `watch-audio-subtitle.html`, który ma ticket 10) nie ma przypadku L3 w prawdziwym Edge: `l3-fixture-cases.mjs` daje dla każdego `executed=0`. Część `watch` pozycji mapy `check-netflix-screens#6` ma status `gap` z właścicielem tej epiki (Done when 2 i 6, R9).

**Approach:** Nowy plik `web/page/edge/netflix-watch.edge.test.ts` z przypadkami nazwy ekranu i zachowania wspólnego dla każdego zrzutu: pasek i ring na jego przyciskach, kierunek, oś czasu, panele (prędkość, odcinki, głośność; OK i Back), podpowiedzi i nakładki (ring bez klawisza, OK klika). `layout.css` dostaje trzy reguły rozmiaru. Przypadek ujemny (verify 2) to szósty test w `tools/l3-mutation.test.mjs`.

## Boundaries & Constraints

**Always:**
- Każdy przypadek z Edge powstaje przez `fixtureSuite`/`fixtureCase` z listą plików, na których stoi; jeden start Edge na przypadek (`launchEdge` w przypadku, `close` w `afterEach`, jak w `netflix-detail.edge.test.ts`); każdy przypadek kończy `expect(run.errors).toEqual([])`. Każdy fixture otwiera się pod `/watch/<id>` (`new URL('/watch/1', startUrl)`): driver rozpoznaje `watch` po adresie.
- Asercje tylko na zachowanie (AD-19): nazwa i `root` ekranu (równa wpisowi `screens.json`), selektor drivera, na którym stoi ring, ring w oknie (`ringInWindow`, `scrollX === 0`), indeks w kolejności DOM i `left` względem poprzedniego, `id` elementu z ringiem, `target` z `actionResult`, `handled` z `backResult`, liczba klików i rodzaje zdarzeń na celu (`isTrusted: false`). Bez `aria-label`, tekstu przycisków i stałych liczb elementów: pętle mają górną granicę z DOM (`countOf`, `rowSize`).
- Wait na zdarzenie albo stan z limitem, nigdy stały czas jako warunek (DW-463): `waitMessage`, `settle`, `act`, `back`, `ringWhenSet` (ring stawiany na ticku runtime). Każdy przypadek paska kończy kroki w czasie poniżej 6 s od ostatniego klawisza (driver zdejmuje ring po 6 s, `watch-bar-controller.ts:46`).
- Bodźce i stan strony (słuchacz kliku z `preventDefault`, licznik zdarzeń, `video.volume`) idą przez `run.cdp.evaluate` przed akcją, jak w 4.9 i 4.10. Driver działa bez zmian.
- `layout.css`: tylko rozmiar i miejsce (strażnik `fixture-guard.test.ts`: bez `url(`, `@import`, `//`, `display: none`, słowa `visibility`).
- Pliki `.ts` i `.mjs` jak w repo (LF, ASCII w kodzie); komentarze i nazwy przypadków po angielsku. Pomocniki lokalne w stylu 4.10 (`start`, `screenOf`, `expectRing`, `key`, `ringWhenSet`, `countOf`, `clicksOn`), bez wspólnego modułu (ticket 15).

**Never:**
- Zmiana `tools/cdp.mjs`, `tools/cdp.d.mts`, `tools/cdp.test.mjs`, `web/page/edge/harness.ts`, `page-steps.ts`, `fixture-cases.ts`, istniejących plików `*.edge.test.ts`, `web/vitest.edge.config.ts`, `web/package.json`, plików C# w `tests/`, `tools/run-gates.ps1`, `tools/run-all-check-selftests.ps1`, `ci.yml`.
- Zmiana drivera (`web/page/drivers/netflix/*.ts`), runtime (`web/page/runtime/`), plików HTML fixture'ów; `screens.json` ma wpisy wszystkich 9 plików, więc też bez zmian.
- Zmiana `tools/coverage-map.json` (tylko ticket 14), architektury, starych wpisów DW. Wpis DW-410. Refaktor pomocników 4.9/4.10 (ticket 15).
- Drugi Back bez ringu na pasku: driver woła `history.back()` albo `navigate('/browse')` (`driver.ts:797-798`), a `Fetch` gubi dokument. Edge z oknem, konto Netflix, `tools/check-*` jako żywy check, aplikacja, testy `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Każdy z 9 plików, start | `/watch/1`, bez klawisza | `screen {watch, root:false}` = wpis `screens.json`; jeden `hello` | — |
| `watch.html`, pasek | `down`, `right` do `none`, `left`, `up`, `up`, `down` | `down`: ring na przycisku play/pause, ≥ 1 `pointermove` bez zaufania na `player`; `right`: kolejny przycisk paska (`left` większy) aż do `none` z tym samym `id`; `left` o jeden; `up`: ring na `timeline`; `up` `none`; `down`: ten sam `id` co przed `up` | — |
| `watch.html`, Back | ring na pasku, jeden Back | `backResult {handled:true}`, brak ringu | — |
| `watch-bar.html`, ring paska | `down` | ring na przycisku play/pause (cel testu ujemnego) | — |
| `watch-bar.html`, OK | licznik klików; `ok` na play/pause; `right` do `control-episodes`, `ok`, `ok` | 1 klik play/pause, `target player`; na przycisku panelu: `target panel`, ≥ 1 zdarzenie najechania (`pointerover`/`pointerenter`/`mouseover`/`mouseenter`) bez zaufania, 0 klików; drugie `ok` w 2 s: `none` | — |
| `watch-skip-intro.html` | bez klawisza; `up`; `ok` | ring na podpowiedzi (`PROMPTS`) w oknie; `up` `none`; `ok`: `target prompt`, 1 klik | — |
| `watch-skip-intro.html`, pasek i Back | `down`, Back | `down`: ring na play/pause; Back `{handled:true}`, ring wraca na podpowiedź (ten sam `id`) | — |
| `watch-next-episode.html` | bez klawisza; `up`; `ok` (przed jakimkolwiek `down`) | ring na podpowiedzi; `up` `none`; `ok`: `target prompt`, 1 klik | — |
| `watch-series-end.html`, `watch-still-watching.html` | bez klawisza; `right`, `left`; `ok` | ring na głównym przycisku nakładki (pierwszy z `continue` w `data-uia`, inaczej pierwszy; poza `CHROME`); `right`: następny przycisk nakładki, `left`: ten sam `id`; `ok`: `target overlay`, 1 klik na nim | — |
| `watch-speed.html` | bez klawisza; `left` do `none`, `right`, `up`, `down`, `ok` | ring na `playback-speed-item-active`; `left` indeks −1 aż do `none`; `right` +1; `up`/`down` `none`; `ok`: `target panel`, 1 klik na pozycji | — |
| `watch-speed.html`, Back | Back, `ok` | `{handled:true}`; zdarzenia wyjścia bez zaufania na korzeniu panelu (≥ 1); ring na `control-speed`; `ok` w 2 s: `none` | — |
| `watch-episodes.html` | bez klawisza; `down` do `none`, `up` do `episode-pane-back`, `up`, `left`, `right` | ring na odcinku z `episode-pane-item-now-playing`; `down` +1 aż do `none`; `up` −1 do indeksu 0, potem `none`; `left`/`right` `none` | — |
| `watch-episodes.html`, OK i Back | (a) `ok` na odcinku; (b) Back | (a) `target panel`, 1 klik na odcinku, brak ringu; (b) `{handled:true}`, ring na `control-episodes` | — |
| `watch-volume.html` | bez klawisza; `left`, `right`, `ok`; `video.volume = 1`, `up`; `video.volume = 0.5`, `up`, `down`; Back | ring na `scrubber`; `left`/`right`/`ok` `none`; `up` przy 1: `none`; przy 0,5: `up`/`down` `target panel`, sekwencja wskaźnika bez zaufania z 1 klikiem na `scrubber`; Back: ring na `[data-uia^="control-volume-"]` | — |
| Przypadek ujemny (verify 2) | kopia `watch-bar.html` bez przycisku `control-play-pause-*`, `MS_FIXTURE_DIR`, zestaw `watch-bar.html` | dziecko Vitest kod ≠ 0; przypadek ringu paska `failed` z „the ring is not on a playPause”; przypadek ekranu `passed`; `watch-bar.html` `executed` > 0 | — |

</intent-contract>

## Code Map

- `web/page/edge/netflix-detail.edge.test.ts` (4.10; tylko do odczytu) -- wzór pliku: komentarz nagłówka, `afterEach` `:65-73`, `listedScreen` `:76-81`, `pageUrl` `:88-90`, `start(file, url)` `:93-98`, `screenOf` `:101-103`, `expectRing` `:116-121`, `key` `:124-128`, `ringWhenSet` `:134-154`, `countOf` `:168-170`, `clicksOn`/`countClicks` `:173-190`; zdarzenia wyjścia panelu z `isTrusted` `:569-589`; przypadek bez Edge ze `screens.json` `:621-626`.
- `web/page/edge/page-steps.ts` (bez zmian) -- `ringState(run, probe)` z `RingProbe` (`selectors`, `row {container, item}`), `ringInWindow`, `act(run, key, probe)` (`result`, `target`, `ring`), `back(run)` (`handled`), `messagesOf`.
- `web/page/drivers/netflix/watch-dom.ts` (tylko do odczytu) -- `WATCH_VIEW` `:8`, `PROMPTS` `:11`, korzenie paneli `:15-22`, `CHROME` `:23` (nakładka = pokazany przycisk w `WATCH_VIEW` poza `CHROME`, `:33-37`), główna akcja nakładki `/continue/i` albo pierwszy przycisk `:25,39-41`.
- `web/page/drivers/netflix/watch-panel-kinds.ts` (tylko do odczytu) -- przyciski paneli `:16-22` (prędkość, odcinki, głośność: najechanie bez kliku; audio i napisy: `click()`), pozycja startowa `startItem` (prędkość: `playback-speed-item-active`; odcinki: odcinek z `episode-pane-item-now-playing`; głośność: `scrubber`), sąsiad `neighbour` (prędkość ←/→, odcinki ↑/↓, bez zawijania).
- `web/page/drivers/netflix/watch-bar-controller.ts` (tylko do odczytu) -- sloty paska bez zawijania `:14-23,218-226`; `↑` na `timeline` `:209-216`; OK: `click()` i `player` albo otwarcie panelu `:229-234`; `↓` z osi wraca na przycisk `:248-269`; zdarzenia `pointermove`/`mousemove` na `player` `:32-39,88-94`; zdjęcie ringu po 6 s `:46,309-311`.
- `web/page/drivers/netflix/watch-panel-controller.ts` (tylko do odczytu) -- `PANEL_WAIT_MS` 2000 `:16,204` (drugie OK w tym czasie: `none` `:229`); zamknięcie zdarzeniami wyjścia `:152-161`; klawisze w panelu `:264-289`; OK na odcinku zamyka panel `:238-247`.
- `web/page/drivers/netflix/watch-volume.ts` (tylko do odczytu) -- `volumeStep` czyta `video.volume`, ±0,1, `none` na granicy `:17-27`; wideo bez źródła ma `volume` 1.
- `web/page/drivers/netflix/driver.ts` (tylko do odczytu) -- `watch` po adresie `/watch` `:70` i `watch-video` `:563`; ring podpowiedzi na ticku `:420-428`, nakładki `:434-442`; `↓` bez ringu pokazuje pasek `:621`; OK na podpowiedzi `:624-627`; `onBack` na `watch` (panel → pasek → podpowiedź → `history.back`) `:781-799`.
- `web/page/drivers/netflix/fixtures/layout.css` -- dziś 14 reguł. Bez reguł: pusty `timeline` w `watch.html` ma wysokość 0; pozycje `role="option"` paneli odcinków i `scrubber` mają wysokość 0 (sonda 1), więc `ringInWindow` jest fałszywe.
- `web/page/drivers/netflix/fixture-guard.test.ts:23-31` -- strażnik arkusza (tylko do odczytu).
- `tools/l3-mutation.test.mjs` -- `makeFolder(name, files, change, changed)` `:59`, `runTracer(name, dir, pattern, testFile)` `:70`, `assertion` `:80`, `counts` `:86`; wzór testu ujemnego 4.10 `:188-223` (stałe zestawu i przypadków `:32-34`).
- `tools/l3-fixture-cases.mjs` (tylko do odczytu) -- `executed` na plik z raportu JSON.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/fixtures/layout.css` -- dodać `[data-uia="timeline"] { display: block; min-height: 8px; }`, `[data-uia="episode-pane"] [role="option"], [data-uia="season-pane"] [role="option"] { display: block; width: 240px; height: 40px; }` i `[data-uia="scrubber"] { display: block; width: 40px; height: 120px; }`; jedno zdanie w komentarzu nagłówka (oś czasu, pozycje listy odcinków i suwak głośności mają wysokość). -- bez reguł ring na osi `watch.html`, na odcinku i na suwaku ma wysokość 0 (sonda 1).
- [x] `web/page/edge/netflix-watch.edge.test.ts` -- nowy plik: przypadki z tabeli „Przypadki i pozycje mapy” (Design Notes), lokalne pomocniki w stylu 4.10, sondy `RingProbe` paska (`row` po przyciskach paska w kolejności DOM), podpowiedzi, nakładki i paneli; licznik zdarzeń w stronie (rodzaj, `data-uia` celu, `isTrusted`); przypadek bez Edge „screens.json gives each fixture of this file the screen that its cases expect”; komentarz nagłówka pliku jak w 4.10. -- verify (1), (3).
- [x] `tools/l3-mutation.test.mjs` -- szósty test „removing the play/pause button of the bar gives a red ring case”: `makeFolder` z `['watch-bar.html']` i zmianą `watch-bar.html` (usuwa każdy `<button data-uia="control-play-pause-…" …></button>`, asercja: usunięto ≥ 1), `runTracer` z `-t` tytułu zestawu `watch-bar.html` na `page/edge/netflix-watch.edge.test.ts`; asercje z macierzy (komunikat ringu dopasowany dokładnie); zdanie w komentarzu nagłówka pliku. -- verify (2).
- [x] Ten plan -- komendy, kody wyjścia, commit, czasy (krok `npm-test-edge`, `selftests` i przyrost bramki), liczby przypadków na plik, logi i czerwone testy w `## Verification`; przegląd verify (3) i zamknięcie pozycji mapy w Implementation Notes.

**Acceptance Criteria:**
- Given gałąź z całą zmianą na ALDER, when biegnie `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=<plik>"` w `web/`, then kod 0, każdy przypadek `netflix-watch.edge.test.ts` ma `passed`, a `node tools/l3-fixture-cases.mjs <plik>` daje `executed` ≥ 2 dla każdego z 9 plików `watch*` tego ticketu i brak linii `L3 FIXTURE-UNKNOWN`.
- Given ta gałąź, when biegnie `node --test tools/l3-mutation.test.mjs`, then kod 0, 6 testów `pass`, w tym nowy test ujemny `watch-bar.html`.
- Given ta gałąź, when biegnie `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.16`, then ostatnia linia `GATE PASS` (w tym `npm-typecheck`, `npm-test`, `dotnet-test` z `--filter "Category!=Desktop"`), linia `RUNNER vitest-edge passed=<n> failed=0 skipped=0` z `<n>` ≥ 86 (60 + 26).
- Given ta gałąź, when czytamy `git diff --stat a34c8001a0e13d08565232ec7369968975ce6d2b`, then zmienione są tylko `layout.css`, `netflix-watch.edge.test.ts`, `tools/l3-mutation.test.mjs` i ten plan (plus `deferred-work.md`, gdy dev albo review doda wpis `DW-NEW-4.16-<k>`).

## Implementation Notes

- Zrobione (2026-12-06, Dev 4.16, ALDER): `layout.css` ma trzy reguły z planu; `web/page/edge/netflix-watch.edge.test.ts` ma 25 przypadków z Edge i 1 bez Edge; `tools/l3-mutation.test.mjs` ma szósty test. Driver, runtime, fixture'y HTML, `tools/cdp.mjs`, `run-gates.ps1`, `coverage-map.json` bez zmian.
- Przypadki na plik (`executed`, z `l3-fixture-cases.mjs`): `watch.html` 2, `watch-bar.html` 4, `watch-skip-intro.html` 3, `watch-next-episode.html` 2, `watch-series-end.html` 2, `watch-still-watching.html` 2, `watch-speed.html` 3, `watch-episodes.html` 4, `watch-volume.html` 3. Tabela w Design Notes dawała 3, 4, 3, 2, 2, 2, 3, 3, 3: `watch.html` ma 2 (ekran i pasek razem z Back), `watch-episodes.html` ma 4 (OK i Back to osobne przypadki). Każdy z 9 plików ma `executed` ≥ 2 (AC 1).
- Zamknięcie pozycji mapy (zmienia ją tylko ticket 14): część `watch` pozycji `check-netflix-screens#6` ma przypadek ekranu (`watch`, `root: false`) dla każdego z 9 plików. Zachowanie paska, paneli, podpowiedzi, nakładek i głośności ma przypadki wymienione wyżej.
- Przegląd verify (3): przypadki sprawdzają nazwę i `root` ekranu, selektor z ringiem, `ringInWindow`, indeksy w DOM, `target`, `handled`, liczbę kliknięć i rodzaje zdarzeń z `isTrusted: false`; bez `aria-label`, tekstów i stałych liczb elementów. Czas jest tylko limitem czekania (`waitMessage`, `settle`, `ringWhenSet`), nigdy warunkiem.

## Plan Change Log

## Review Triage Log

### 2026-12-06 — Review pass (próba 1 dev; zapis w próbie 2)
- verdicts: wiersze z surowych wyników 4 soczewek (`blind-hunter`, `edge-case-hunter`, `verification-gap`, `intent-alignment`) nie przetrwały: próba 1 przerwana limitem czasu bramki nie zapisała ich do planu. Zapisana jest tylko klasyfikacja próby 1 z handoffu: 0 high, 0 medium, 2 low (patch), reszta `false` albo `low` odrzucona (te same pomocniki co w 4.10). Liczb per soczewka nie da się odtworzyć bez ponownego przeglądu; nie powtarzano go (limit użycia).
- findings:
  - `[low]` `[patch]` Brak końcowego znaku nowej linii w nowym pliku `web/page/edge/netflix-watch.edge.test.ts` — dodano `\n` na końcu pliku (commit 63a52479f44f332a8cb1f1fdf155248b3381ba67). Plik `tools/l3-mutation.test.mjs` nie ma go też na bazie `a34c8001`, więc nie jest to zmiana tego ticketu i zostaje bez zmian.
  - `[low]` `[patch]` Dziennik zdarzeń (`logEvents`) nie zapisywał `data-uia` celu, więc komunikat porażki `expectUntrusted` nie wskazywał elementu — `LoggedEvent` ma pole `uia`, `logEvents` je wypełnia z `event.target.getAttribute('data-uia')` (commit 63a52479). Przypadki porównują tylko `type` i `trusted`, więc asercje bez zmian.
  - `[false]`/`[low]` `[reject]` Pozostałe uwagi soczewek (powtórzone pomocniki z 4.9 i 4.10, `LoggedEvent` bez wspólnego modułu, stałe selektorów) — pomocniki w stylu 4.10 są wymagane przez plan (Boundaries), wspólny moduł to ticket 15. Wpis każdej uwagi z osobna nie został zachowany (patrz wyżej).

## Design Notes

**Przypadki i pozycje mapy** (tytuły po angielsku, dev może je skrócić, sens zostaje). Plan zapisuje zamknięcie pozycji; mapę zmienia tylko ticket 14. Każdy przypadek „screen” zamyka część `watch` pozycji `check-netflix-screens#6` (`watch`, `root: false` w prawdziwym Edge); część `modal` zamknął ticket 10.

| Zestaw (plik) | Przypadki | Liczba |
|---|---|---|
| `watch.html` | screen; pasek: `down` → play/pause, `right` do `none`, `left`, `up` → `timeline`, `up` `none`, `down` → ten sam przycisk; Back na pasku → brak ringu | 3 |
| `watch-bar.html` | screen; `down` → ring na play/pause (cel testu ujemnego); OK na play/pause → 1 klik, `player`; OK na `control-episodes` → `panel`, najechanie bez kliku, drugie OK `none` | 4 |
| `watch-skip-intro.html` | screen; ring na podpowiedzi bez klawisza, `up` `none`, OK → `prompt`, 1 klik; `down` → play/pause, Back → ring wraca na podpowiedź | 3 |
| `watch-next-episode.html` | screen; ring na podpowiedzi bez klawisza, `up` `none`, OK → `prompt`, 1 klik | 2 |
| `watch-series-end.html` | screen; ring na głównym przycisku nakładki, `right`/`left`, OK → `overlay`, 1 klik | 2 |
| `watch-still-watching.html` | screen; jak wyżej | 2 |
| `watch-speed.html` | screen; ring na aktywnej prędkości, ruch, OK → 1 klik; Back → ring na `control-speed`, zdarzenia wyjścia bez zaufania, OK `none` | 3 |
| `watch-episodes.html` | screen; ring na bieżącym odcinku, ruch do krawędzi, `left`/`right` `none`, OK → 1 klik, brak ringu; Back → ring na `control-episodes` | 3 |
| `watch-volume.html` | screen; ring na suwaku, `left`/`right`/`ok` `none`, `up` przy `volume` 1 `none`, przy 0,5 `up`/`down` → `panel` i sekwencja wskaźnika z kliknięciem; Back → ring na przycisku głośności | 3 |

Razem 25 przypadków z Edge i 1 bez Edge. Na plik (`executed`): 3, 4, 3, 2, 2, 2, 3, 3, 3.

- Decision (2026-12-06 (auto), Plan 4.16): reguły `layout.css`. Sonda 1 bez reguł: odcinki i `scrubber` mają 730 × 0, oś `watch.html` ma wysokość 0. Sonda 2 z trzema regułami: odcinki 240 × 40 jeden pod drugim (`down`/`up` po indeksie, `episode-pane-back` na indeksie 0), `scrubber` 40 × 120, oś 730 × 8; oś `watch-bar.html` bez zmiany (zawiera suwak 40 px). Pozycje prędkości (`role="button"`) i przyciski mają 40 × 40 z istniejącej reguły.
- Decision (2026-12-06 (auto), Plan 4.16): zachowanie z sond 1 i 2 (ALDER, baza): `watch.html` bez ringu do klawisza, `down` → `control-play-pause-pause`, sloty w prawo do `control-speed`, potem `none`; `up` → `timeline`, `up` `none`, `down` wraca; Back chowa ring. `watch-bar.html`: OK na play/pause → klik, `player`; OK na przycisku panelu → `panel`, drugie OK `none`. Podpowiedź i nakładka mają ring na ticku (ok. 0,2 s po `screen`, stąd `ringWhenSet`). `watch-next-episode.html`: OK po `down` daje `none` (prośba o pasek czeka 2,5 s, `watch-bar-controller.ts:171`), więc przypadek daje OK przed `down`. Prędkość, odcinki, głośność: ring na pozycji startowej na ticku, Back → zdarzenia wyjścia na korzeniu panelu i na przycisku, ring na przycisku panelu, OK w 2 s `none`. Głośność: `volume` 1 → `up` `none`; 0,5 → `up` daje `panel` i 11 zdarzeń wskaźnika z kliknięciem na `scrubber`. Każdy przypadek: jeden `hello`, `errors` puste, ok. 1,2–1,5 s.
- Decision (2026-12-06 (auto), Plan 4.16): przypadek ujemny verify (2) usuwa przycisk play/pause z kopii `watch-bar.html`. Sonda 3: ekran zostaje `watch`, a `down` stawia ring na `control-back10`, więc przypadek ringu paska jest czerwony na asercji rodzaju („the ring is not on a playPause”, gdy klucz sondy to `playPause`), a przypadek ekranu zielony. Jeden bieg dziecka, bez kopii kontrolnej (jak 4.9 i 4.10).
- Decision (2026-12-06 (auto), Plan 4.16): czas bramki. Sondy: ok. 1,2–1,5 s na przypadek, więc `npm-test-edge` ok. +35 s, a `selftests` ok. +5 s (jedno dziecko Vitest): razem ok. +40 s, poniżej progu 2 min z Notes epiki. Dev mierzy krok `npm-test-edge`, `node --test tools/l3-mutation.test.mjs` i całą bramkę i podaje przyrost wobec 4.10. DW-410 nie jest częścią tego ticketu.
- Decision (2026-12-06 (auto), Plan 4.16): błędu drivera sondy nie znalazły. Gdy dev znajdzie przypadek, w którym driver łamie zachowanie L2: wpis `DW-NEW-4.16-<k>` w `deferred-work.md` z dowodem, bez zmiany drivera, a przypadek sprawdza tylko zachowanie, które zachodzi.

**Wyprowadzenie z L2 (czego L3 nie powtarza, z powodem):**
- Pasek ukryty i pokazany później (`watch-bar.test.ts`: pierwszy tick albo nic po 2,5 s), przerysowanie W7, nakładka i podpowiedź, która pojawia się albo znika (`watch-prompts.test.ts`, `watch-interrupt.test.ts`): wymagają zmian DOM, które robi skrypt Netflixa; zrzuty mają stan stały.
- Zdjęcie ringu po 6 s, przytrzymanie paska W11 (co 750 ms), `PANEL_DISMISS_MS` i ponowienie zdarzeń wyjścia po 2 s (`watch-bar-memory.test.ts`, `watch-panels.test.ts`): zegary ściany (fałszywe w L2); w L3 dają stały czas jako warunek (DW-463).
- Otwarcie panelu po OK (panel rysowany 1,5 s po najechaniu), zmiana sezonu i przewijanie listy odcinków, przesunięcie aktywnej prędkości po kliknięciu: rysuje to Netflix (zastępnik L2 i prostokąty z zaślepki). L3 sprawdza zdarzenia i kliknięcia drivera oraz panele, które zrzut ma już otwarte.
- Zmiana głośności o 10 % i nazwa przycisku `-high/-low/-off` (`watch-volume.test.ts`): ustawia je program obsługi Netflixa; L3 sprawdza sekwencję wskaźnika na suwaku i `none` na granicy.
- Oś czasu: ←/→/OK jako zaufane klawisze i `Space` po `play()` (`watch-timeline.test.ts`, `watch-keys.test.ts`): wideo bez źródła i klawisze zaufane hosta (AD-19, „Czego L3 nie sprawdza”: DRM, foreground, dźwięk). Strzałki na podpowiedzi jako zaufane klawisze: to samo.
- Drugi Back na pasku (`history.back`): opuszcza dokument fixture'u; zachowanie w jednym dokumencie sprawdza ticket 10 (modal → `watch` → Back).
- Kształt ringu (wewnętrzny w panelu, zewnętrzny na pasku): L2 czyta styl; L3 sprawdza element z ringiem, nie jego wygląd.
- Pamięć paska i fakty odtwarzania z modelu odtwarzacza (`watch-bar-memory.test.ts`): zrzut nie ma modelu; ticket 17. Arkusz konstruowany paska przewijania (`watch-scrollbar.test.ts`): poza zakresem opisu ticketu.
- `check-watch-panel.test.ts` i `check-watch-prompt.test.ts` sprawdzają wyrażenia żywego checku (`tools/check-netflix-dpad/page-expressions.ps1`); L3 sprawdza to samo zachowanie przez transport hosta, bez tych wyrażeń.

## Verification

**Commands:**
- `npm ci` i `npm run contracts` w `web/` (raz, przed biegami) -- expected: kod 0.
- `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.16-dev-edge.vitest.json"` w `web/` -- expected: kod 0, wszystkie przypadki `passed`, 0 `skipped`; zapisać czas i liczbę testów.
- `node tools/l3-fixture-cases.mjs C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.16-dev-edge.vitest.json` -- expected: kod 0, `executed` ≥ 2 dla 9 plików `watch*` tego ticketu, brak `L3 FIXTURE-UNKNOWN`; liczby na plik do planu.
- `node --test tools/l3-mutation.test.mjs` -- expected: kod 0, 6 `pass`, 0 `fail`; zapisać czas.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.16` -- expected: `GATE PASS`; jedyny pełny bieg `dotnet test` (z `--filter "Category!=Desktop"`), `npm test` i `npm run typecheck`; zapisać czas kroków `npm-test-edge`, `selftests` i całej bramki, linie `RUNNER vitest-edge`, `RUNNER node`, `DOTNET`, `MAP`, `EDGE`.
- Po bramce: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` -- expected: `0`.
- `git diff --stat a34c8001a0e13d08565232ec7369968975ce6d2b` -- expected: tylko pliki z AC 4.
- Każdy pełny bieg testów: całe wyjście do `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\4.16-dev-test-<k>.log`; w planie ścieżka, kod wyjścia, commit i nazwa każdego czerwonego testu.

**Live (not-applicable: live checks off):**
- `tools/check-netflix-screens.ps1` (krok 6, część `watch`) i `tools/check-netflix-dpad.ps1` (pasek, panele, podpowiedzi) na koncie: `not-applicable`, powód `live checks off`. Edge z oknem, konto Netflix, aplikacja, prawdziwe odtwarzanie, dźwięk: `not-applicable`, powód `live checks off`. Headless Edge w `npm run test:edge` i w dziecku `l3-mutation.test.mjs` to L3/L4 na fixture'ach (AD-18, AD-19), nie żywy check.

**Record (plan, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06, commit `a34c8001a0e13d08565232ec7369968975ce6d2b`, stan bazowy bez zmian kodu; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- `npm ci` kod 0 (`4.16-plan-npmci.log`); `npm run contracts` kod 0 (`4.16-plan-contracts.log`); `npm run build:page` kod 0 (`4.16-plan-build.log`).
- Sondy (plik tymczasowy `web/page/edge/zz-probe-416.edge.test.ts`, usunięty, poza gitem): `npx vitest run --config vitest.edge.config.ts page/edge/zz-probe-416.edge.test.ts` trzy razy. Sonda 1 bez zmian arkusza: kod 1 (`4.16-plan-probe-1.log`; przypadek `watch.html` sondy dał drugi Back bez ringu, driver opuścił dokument: „Inspected target navigated or closed”; stąd pozycja „Never” o drugim Back), 8 z 9 zielonych. Sonda 2 z trzema regułami dopisanymi na czas biegu i cofniętymi (`git checkout`): kod 0 (`4.16-plan-probe-2.log`). Sonda 3 (pasek bez play/pause, usunięcie w stronie): kod 0 (`4.16-plan-probe-3.log`). Wyniki w Design Notes.
- (1) `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.16-plan-edge.vitest.json"`: kod 0, 55 s, 4 pliki, 60 testów `passed`; `l3-fixture-cases.mjs`: 9 plików tego ticketu po 0 `executed` (`watch-audio-subtitle.html` 5); `4.16-plan-test-1.log`. Brak czerwonych testów.
- (2) `node --test tools/l3-mutation.test.mjs`: kod 0, 5 `pass`, 0 `fail`, 23,6 s; `4.16-plan-test-2.log`. Brak czerwonych testów.

**Record (dev, ALDER B760 Pro RS/D4, Windows 11 Home, 2026-12-06; logi w `C:\Users\fpiec\AppData\Local\Temp\mediastation-briefs\`):**
- Próba 1, commit `165bc993422af1f057a5fd760322ce122d45d7f7`: `npm run test:edge -- --reporter=default --reporter=json "--outputFile.json=...\4.16-dev-edge.vitest.json"` w `web/`: kod 0, 83 s, 5 plików, 86 `passed`, 0 `failed`, 0 `skipped` (60 + 26), log `4.16-dev-test-1.log`. `node tools/l3-fixture-cases.mjs` na tym raporcie: kod 0, brak `L3 FIXTURE-UNKNOWN`, liczby na plik w Implementation Notes. `node --test tools/l3-mutation.test.mjs`: kod 0, 6 `pass`, 0 `fail`, 28 s, log `4.16-dev-test-2.log` (nowy test: bez play/pause w kopii `watch-bar.html` przypadek ringu jest czerwony na „the ring is not on a playPause”, przypadek ekranu zielony). Brak czerwonych testów.
- Próba 2, po dwóch łatkach przeglądu, kod w commicie `63a52479f44f332a8cb1f1fdf155248b3381ba67`: `npm run test:edge` (to samo polecenie, raport `4.16-dev-2-edge.vitest.json`): kod 0, 152 s (maszyna obciążona; pomiar czasu z próby 1 jest miarodajny), 5 plików, 86 `passed`, 0 `failed`, 0 `skipped`, log `4.16-dev-2-test-1.log`. `node tools/l3-fixture-cases.mjs` na tym raporcie: kod 0, te same liczby na plik, brak `L3 FIXTURE-UNKNOWN`. `npm run typecheck` w `web/`: kod 0, log `4.16-dev-2-typecheck.log`. Brak czerwonych testów. `l3-mutation` nie powtarzano: łatki nie zmieniły `tools/` ani fixture'ów.
- Edge po biegach: `@(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object CommandLine -like '*ms-l3-edge-*').Count` = 0.
- `git diff --stat a34c8001a0e13d08565232ec7369968975ce6d2b` (bez `_bmad-output`): `layout.css`, `netflix-watch.edge.test.ts`, `tools/l3-mutation.test.mjs`; plus ten plan (AC 4). Bez wpisów `DW-NEW-4.16-<k>`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 4.16`: NIE uruchomiono w tym etapie. Powód: polecenie Ticket Leada (bramkę scalającą uruchamia Epic Lead); bieg z próby 1 został zabity limitem czasu tła Nimbalysta, bez `GATE PASS` (`4.16-dev-test-3.log`, 207 B, nie sprawdzony). AC 3 czeka na bramkę Epic Leada. Przyrost czasu bramki z pomiarów: `npm-test-edge` ok. +28 s (83 s dla 86 testów wobec 55 s dla 60 w planie), `selftests` ok. +4,4 s (28 s wobec 23,6 s): razem ok. +33 s, poniżej progu 2 min z Notes epiki. Całej bramki nie zmierzono.

**Live (not-applicable: live checks off):** każda pozycja z listy wyżej (`check-netflix-screens`, `check-netflix-dpad`, Edge z oknem, konto Netflix, aplikacja, odtwarzanie, dźwięk): `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Etap dev, próba 2 (bmad-build-auto, route `full`), ALDER (B760 Pro RS/D4, Windows 11 Home), baza `a34c8001a0e13d08565232ec7369968975ce6d2b`, 2026-12-06. Poniżej zapis planu; poprzedni wpis (etap plan) zostaje pod nim.

- Zmiana: nowy plik `web/page/edge/netflix-watch.edge.test.ts` (25 przypadków z headless Edge i 1 bez Edge dla 9 fixture'ów `watch*`: ekran, pasek, panele, podpowiedzi, nakładki, głośność); `layout.css` (3 reguły rozmiaru); `tools/l3-mutation.test.mjs` (szósty test ujemny). Commity: `165bc993422af1f057a5fd760322ce122d45d7f7` (kod), `63a52479f44f332a8cb1f1fdf155248b3381ba67` (dwie łatki przeglądu).
- Przegląd (thorough, 4 soczewki): łatki 2 (obie `low`): końcowy newline w nowym pliku; `data-uia` celu w dzienniku zdarzeń. Odroczone: 0. Odrzucone: reszta uwag jako `false` albo `low` (te same pomocniki co 4.10, wymagane przez plan; powód w Review Triage Log). Wiersze per uwaga z próby 1 nie przetrwały (patrz triage log).
- `followup_review_recommended: false` (0 łatek `high`, 0 `medium`).
- Weryfikacja: `test:edge` 86 `passed`, `l3-mutation` 6 `pass`, `typecheck` kod 0, `l3-fixture-cases` ok (każdy plik `watch*` ≥ 2). Bramka `run-gates.ps1` nie uruchomiona w tym etapie (powód w Verification). Pozycje żywe `not-applicable`, `live checks off`.
- Ryzyka: AC 3 (`GATE PASS`, `RUNNER vitest-edge passed=86`) nie ma dowodu z bramki; liczbę 86 potwierdza `test:edge`. Bieg `test:edge` 152 s na obciążonej maszynie; czas bramki do zmierzenia przez Epic Leada.
- Braki tekstu AD (do Open, bez zmiany AD): (1) i (2) z 4.10 bez zmian (zastępniki i bodźce w stronie przez `Runtime.evaluate`); (3) AD-19 nie mówi, że stan odtwarzacza ustawiony w stronie (`video.volume`) jest dozwolonym bodźcem; (4) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a reguła osi czasu używa `min-height`.

### Wpis etapu plan

Status: ready-for-dev. Etap plan (bmad-build-auto, route `full`, `Halt after planning.`), ran on ALDER (B760 Pro RS/D4, Windows 11 Home), baza `a34c8001a0e13d08565232ec7369968975ce6d2b`, 2026-12-06.

- Plan sprawdzony wobec standardu „Ready for Development”: zadania z plikiem i działaniem, kolejność według zależności (arkusz, plik przypadków, test L4, plan), AC w Given/When/Then na wyjściu `npm run test:edge`, `l3-fixture-cases.mjs`, `node --test` i bramki, bez TBD.
- Trzy sondy w headless Edge na fixture'ach (plik tymczasowy, usunięty) potwierdziły przed planem: zerowe wysokości osi, odcinków i suwaka bez reguł arkusza; ruch po pasku, osi, prędkości, odcinkach i suwaku z trzema regułami; OK na podpowiedziach, nakładkach, przyciskach paska i panelu; Back z paneli i paska; przypadek ujemny bez play/pause. Błędu drivera nie znaleziono.
- Testy bazowe: `npm run test:edge` kod 0 (60 passed, 55 s), `node --test tools/l3-mutation.test.mjs` kod 0 (5 pass, 23,6 s). Kod produktu bez zmian.
- Czas bramki: szacunek ok. +40 s (`npm-test-edge` ok. +35 s, `selftests` ok. +5 s); pomiar robi dev.
- Braki tekstu AD (do `Open`, bez zmiany AD): (1) i (2) z 4.10 bez zmian (zastępniki i bodźce w stronie przez `Runtime.evaluate`); (3) nowy: AD-19 nie mówi, że stan odtwarzacza ustawiony w stronie (`video.volume`) jest dozwolonym bodźcem przypadku L3; (4) AD-19 „Układ fixture'ów” wymienia „stałe rozmiary”, a reguła osi czasu używa `min-height`.
- `followup_review_recommended: false` (ustawia go tylko Finalize kroku 4). `warnings`: brak. `deferred`: brak; nowe wpisy DW: brak.
