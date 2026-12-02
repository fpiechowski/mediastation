---
title: 'Nawigacja D-pad w pasku odtwarzacza Netflixa przechodzi też przez przyciski przewijania'
type: feature
ticket: '28'
created: '2026-12-02'
status: built
baseline_revision: '6e8b97fdcd94beba40d7e90957b63e5388f399e6'
route: full
route_source: pinned
risk: low
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: []
deferred:
  - summary: >-
      Architecture text "Ruch po pasku (W1, W10)" still says -10 s and +10 s have no ring.
    evidence: |-
      EXPERIENCE W10 was changed in 6e8b97f (2026-12-02 (auto)) and the driver now rings both buttons, but architecture-mediastation.md (line 224 area) still lists the row without them. This build does not edit architecture.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
    severity: low
---

<intent-contract>

## Intent

**Problem:** W pasku odtwarzacza Netflixa ring D-pad pomija `control-back10` i `control-forward10`. EXPERIENCE W10 (zmiana 2026-12-02 (auto), commit 6e8b97f) daje im teraz ring, a kod (`SLOTS`) i testy dalej mają stary rząd sześciu przycisków.

**Approach:** Dodać dwa sloty po play/pauzie w `SLOTS` i dać im w `barAction` gałąź OK jak dla play/pauzy i „Następny odcinek”: niezaufany klik, pamięć użycia (W1), wynik `player`, ring zostaje. Potem dopasować testy, które zakładały stary rząd, oraz krok 14 live checku `check-netflix-dpad` i jego symulator, żeby `-SelfTest` i przyszły live check znały nowy rząd.

## Boundaries & Constraints

**Always:** Kolejność rzędu: play/pauza, −10 s, +10 s, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość (W10). ←/→ w rzędzie bez zawijania; brakujący albo ukryty przycisk ring pomija (`rowButtons` + `shownOnWatch`). OK na przycisku przewijania wysyła tylko niezaufane zdarzenia (`element.click()`), bez nowego zaufanego klawisza (AD-1). Każdy klawisz liczy czas chowania od nowa (W11) — to robi już wspólny kod `barAction`. Testy pierwsze: nowy test kolejności musi paść na starej logice asercją `expect` (nie błędem kompilacji ani typów), zanim zmieni się `SLOTS`.

**Never:** Nie zmieniać osi czasu (←/→ ±10 s, `timelineKey`), paneli (`watch-panel-controller.ts`, `watch-panel-kinds.ts`, `PanelKind`), czasów `BAR_*`, reguł Back (W5) ani kontrolek bez ringu (`control-nav-back`, `control-flag`, `control-fullscreen-enter`). Nie edytować UX, architektury ani makiety `mockups/key-netflix-watch-bar.html`. Nie dodawać zaufanego klawisza. Nie uruchamiać aplikacji, Edge, live checków ani testów `Category=Desktop`. Nie zmieniać asercji testów, które nie zależą od rzędu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Pełny rząd → | `watch-bar.html`, ↓, potem → 7 razy | ring kolejno: play-pause, back10, forward10, volume-high, next, episodes, audio-subtitle, speed; każdy → daje `ring`; ósme → daje `none`, ring na speed | Brak |
| Rząd ← | ring na volume-high, ← 3 razy | forward10, back10, play-pause; czwarte ← daje `none` | Brak |
| OK na −10 s | ring na `control-back10`, OK | jeden niezaufany klik na tym przycisku, wynik `player`, ring na `control-back10`, brak `trustedKey`, ring trwa do 6 s od tego klawisza | Brak |
| OK na +10 s | ring na `control-forward10`, OK | jak wyżej dla `control-forward10` | Brak |
| Pamięć (W1) | OK na +10 s, Back (pasek znika), ↓ dla tego samego tytułu | ring staje na `control-forward10` | Brak |
| Brak przycisku | `control-back10` usunięty z DOM albo `visibility: hidden` | → z play/pauzy idzie na `control-forward10` | Brak |
| Bez ringu | dowolna droga po rzędzie | `control-nav-back`, `control-flag`, `control-fullscreen-enter` nigdy nie mają ringu | Brak |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/watch-bar-controller.ts:12-21` -- `SLOTS`: wstawić po `play-pause` `{ slot: 'back10', selector: '[data-uia="control-back10"]' }` i `{ slot: 'forward10', selector: '[data-uia="control-forward10"]' }`; poprawić komentarz 12-13 (bez ringu zostają tylko nav-back, flag, fullscreen-enter). `BarSlot` wynika z `SLOTS`, więc typ rośnie sam.
- `web/page/drivers/netflix/watch-bar-controller.ts:225-237` -- `barAction`, gałąź OK: dziś `play-pause`/`next` klikają, reszta idzie do `openPanelFromBar(…, kind: PanelKind)`. Nowe sloty bez gałęzi łamią `tsc` w 232; dodać je do warunku z linii 227 (klik, `remember`, `'player'`) i poprawić komentarz 225-226. Reszta pliku bez zmian: `rowButtons`, `liveRing` (ring wraca na slot po przerysowaniu), `barTarget` (fallback D3 bierze `row[0]`, czyli teraz `back10`, gdy brak play/pauzy), `timelineKey` (↓ z osi: `rowSlot`, potem play/pauza, potem `row[0]`).
- `web/page/drivers/netflix/watch-panel-kinds.ts:6`, `watch-panel-controller.ts:220`, `driver.ts:29,616,752` -- tylko czytać: `PanelKind` jest podzbiorem `BarSlot`, `driver.ts` przekazuje sloty bez `switch`. Bez zmian.
- `web/page/drivers/netflix/fixtures/*.html` -- wszystkie fixture'y `watch*` mają już oba przyciski zaraz po play/pauzie. Bez zmian.
- Testy zależne od rzędu (z mapy po `6e8b97f`; od play/pauzy: back10 = 1 →, forward10 = 2, volume = 3, next = 4, episodes = 5, audio-subtitle = 6, speed = 7):
  - `watch-bar.test.ts:26` `ROW` → 8 wpisów (`walkTo` ogranicza pętlę `ROW.length`). Testy: 327 (kolejność; też nazwa „without the buttons without a ring”), 357 (3 → do audio-subtitle → 5 →; nazwa), 368 (1 → do volume-high), 474 (2 → do next), 678 (1 → do volume-high), 688 (`watch-skip-intro.html`, 1 → do `control-volume-medium` → 3 →).
  - `watch-bar-memory.test.ts:20` `ROW`; 239 (`walkTo('control-speed')`); 270-283: bez play/pauzy pierwszy przycisk rzędu to teraz `control-back10` — zmienić oczekiwanie na `control-back10` (zgodne z D3 i W10).
  - `watch-panels.test.ts:26` `ROW` (wszystkie drogi do `control-speed` przez `walkTo`).
  - `watch-panel.test.ts:179-183` `toButton`: pętla 3 + 1 → do audio-subtitle → pętla 5 + 1.
  - `watch-timeline.test.ts:16` `ROW`; 206 (`toTimeline('control-speed')`); 218: pierwszy przycisk rzędu bez play/pauzy to `control-back10`, a ukrywanie po `ROW` musi objąć oba przyciski przewijania.
  - `watch-volume.test.ts:28` `ROW` -- nie pada, zmienić dla spójności.
  - `check-watch-panel.test.ts:118-129` (1 → daje dziś `control-volume-high`), `check-watch-prompt.test.ts:266` (2 → do `control-next` → 4 →), `action-target.test.ts:391-410` (`watch.html`: 2 → do audio-subtitle → 4 →; `targets()` dostaje dwa `'ring'` więcej).
  - Bez zależności od rzędu: `watch-bar-fixtures.test.ts` (`BAR_CONTROLS` sprawdza tylko obecność), `watch-keys.test.ts`, `driver.test.ts`, `watch-interrupt.test.ts`, `watch-prompts.test.ts`.
- `tools/check-netflix-dpad/steps-14-watch-panel.ps1:12` -- `$script:WatchBarRow` (stary rząd; `Get-BarSlot` daje −1 dla back10/forward10, więc kroki (2) w 262 i (5) w 298-316 padną na prawdziwym Netflixie). Dodać `'control-back10'`, `'control-forward10'` po `'control-play-pause-'`; w kroku (5) limit 5 → 6 (pętla i komunikat „after 5 presses”). Plik ma limit 600 linii (`check-dpad-verdict.ps1`, `split-files`), dziś 450.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1:50-53` -- opis „right, at most 5 times” → 6.
- `tools/check-watch-keys-prompt.ps1` -- symulator kroku 14 (część `-SelfTest`): `$SimRow` (130) i stałe indeksy `barRing` (225, 266, 303-323, 346, 369-370, 830, 900), oczekiwany ciąg klawiszy w 536 (`right:control-volume-high,…`) i opis „row of six buttons” w nagłówku. Przestawić na rząd ośmiu przycisków, tak żeby symulator opisywał prawdziwy driver.

## Tasks & Acceptance

**Execution:**
- [ ] `web/` -- `npm ci` (worktree nie ma `node_modules`), potem `npm run contracts` -- wymagane przed `typecheck` i testami (AGENTS.md, „Web tests”).
- [ ] `web/page/drivers/netflix/watch-bar.test.ts` -- najpierw testy: `ROW` na 8 wpisów; nowy `describe` „W10 (backlog-28): the seek buttons have a ring” z testami: → przez cały rząd w kolejności W10 i ← z powrotem (lista odwiedzonych porównana z `ROW` przez `toEqual`); OK na `control-back10` i na `control-forward10` (jeden klik w `clicks`, wynik `player`, ring zostaje, `trusted()` puste, ring trwa jeszcze `BAR_RING_MS - 500` po OK); brak `control-back10` w DOM → z play/pauzy idzie na `control-forward10`; nav-back, flag, fullscreen-enter nigdy bez ringu podczas przejścia. Uruchomić `npx vitest run page/drivers/netflix/watch-bar.test.ts` na starym `SLOTS` i zapisać w planie nazwę czerwonego testu i komunikat asercji -- AC5.
- [ ] `web/page/drivers/netflix/watch-bar-memory.test.ts` -- test: OK na `control-forward10`, Back, ↓ → ring na `control-forward10` (W1) -- pamięć użycia.
- [ ] `web/page/drivers/netflix/watch-bar-controller.ts` -- `SLOTS` i gałąź OK jak w Code Map; komentarze zgodne z nowym W10 -- sedno zmiany.
- [ ] `web/page/drivers/netflix/watch-bar.test.ts`, `watch-bar-memory.test.ts`, `watch-panels.test.ts`, `watch-panel.test.ts`, `watch-timeline.test.ts`, `watch-volume.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts`, `action-target.test.ts` (linie w Code Map) -- `ROW` na 8 wpisów, liczby → albo `walkTo(...)` tak, żeby każdy test dochodził do tej samej kontrolki co przed zmianą; oczekiwanie „pierwszy przycisk rzędu” → `control-back10`; nazwy testów, które mówią o przyciskach bez ringu w rzędzie, zgodne z W10. Nie zmieniać innych asercji -- AC4 ticketu.
- [ ] `tools/check-netflix-dpad/steps-14-watch-panel.ps1`, `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `tools/check-watch-keys-prompt.ps1` -- nowy rząd, limit 6 → do audio-subtitle, symulator z ośmioma przyciskami -- live check i jego self-test zgodne z driverem.

**Acceptance Criteria:**
- Given pasek pokazany przez ↓ na fixture'ze `watch-bar.html` z ringiem na play/pauzie, when test wciska → siedem razy, then `npm test` pokazuje zielony test, w którym ring przechodzi play/pauza, −10 s, +10 s, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość, a ósme → daje `none`.
- Given ten sam test uruchomiony na kodzie z `baseline_revision`, when biegnie `npx vitest run page/drivers/netflix/watch-bar.test.ts`, then pada asercją `expect` z komunikatem różnicy list (nie błędem kompilacji), a plan zapisuje nazwę testu i komunikat.
- Given ring na `control-back10` albo `control-forward10`, when przychodzi OK, then test widzi jeden niezaufany klik na tym przycisku, wynik `player`, ring na tym samym przycisku i żadnego `trustedKey`.
- Given cały zestaw po zmianie, when biegną `npm run typecheck`, `npm test`, `npm run build:page` i `dotnet test --filter "Category!=Desktop"`, then każde polecenie kończy się kodem 0.
- Given `tools/check-netflix-dpad.ps1 -SelfTest`, when biegnie po zmianie skryptów kroku 14, then kończy się kodem 0, a symulator przechodzi rząd ośmiu przycisków.

## Implementation Notes

- 2026-12-02, etap dev (`bmad-build-auto`, route `full`), maszyna ALDER. Testy pierwsze: `ROW` i nowy `describe` w `watch-bar.test.ts` poszły przed zmianą `SLOTS`; czerwony przebieg niżej.
- Kod: `watch-bar-controller.ts` — dwa sloty `back10` i `forward10` po `play-pause` w `SLOTS`; gałąź OK z `play-pause`/`next` obejmuje oba (`click()`, `remember`, `'player'`); komentarze zgodne z W10. Nic więcej w `web/` poza testami.
- Testy: `ROW` na 8 wpisów w `watch-bar`, `watch-bar-memory`, `watch-panels`, `watch-timeline`, `watch-volume`; liczby `→` zastąpione przez `walkTo(...)` albo pętle (`watch-panel` 3→5, `check-watch-panel` 1→3, `check-watch-prompt` 2→4, `action-target` 2→4 i `targets()` z pięcioma `'ring'`); oczekiwanie „pierwszy przycisk rzędu bez play/pauzy” zmienione na `control-back10` w `watch-bar-memory` i `watch-timeline`. Nowe testy: `describe` „W10 (backlog-28)” w `watch-bar.test.ts` (kolejność w obie strony, ← od głośności, OK na −10 s i +10 s, brak przycisku usunięty i `visibility: hidden`, brak obu, bez ringu dla nav-back/flag/fullscreen-enter) i `it.each` w `watch-bar-memory.test.ts` (OK na przycisku przewijania, Back, ↓).
- Narzędzia: `steps-14-watch-panel.ps1` (`$script:WatchBarRow`, krok (5) limit 6 i komunikat), `steps-14-watch-keys.ps1` (opis), `check-watch-keys-prompt.ps1` (`$SimRow` na 8 wpisów, indeksy 1→3, 3→5, 4→6, 5→7, oczekiwany ciąg klawiszy kroku 14 i 9 × `ring`). Pliki `tools/` bez znaków spoza ASCII: `check-dpad-verdict.ps1` (case `split-files`) pada na każdym; znak „−” w komentarzu zamieniony na „-”.
- Decyzja 2026-12-02 (auto): commit przez `git commit` po ścieżkach, nie przez widżet propozycji Nimbalyst: sesja jest bez człowieka, a brief i AGENTS.md każą commitować po ścieżkach.
- Krok `Move-WatchBarTo` w krokach 14 (`-Max 2` i `-Max 4`) bez zmian: od audio do prędkości/odcinków to nadal 1–2 klawisze, a od odcinków/prędkości w lewo do głośności 2–3.

## Plan Change Log

## Review Triage Log

### 2026-12-02 — Review pass
- verdicts: 13 findings — high 0, medium 0, low 7, false 2, maybe-false 0, 4 opisowe (verification-gap bez luk, trzy uwagi intent-alignment; `[none]`)
- findings:
  - `[low]` `[patch]` Blind Hunter: nazwa testu „OK na przycisku przewijania” obiecuje „6 s”, a test sprawdza ring 5,5 s po klawiszu — nazwa zmieniona na „the ring is still on it 5.5 s after the key”.
  - `[low]` `[defer]` Blind Hunter: tekst architektury (`architecture-mediastation.md`, „Ruch po pasku (W1, W10)”) nadal mówi, że przyciski przewijania nie mają ringu — poprawka edytuje architekturę, której ten build nie zmienia; wpis w `deferred`.
  - `[low]` `[reject]` Blind Hunter: trzymane OK na −10 s/+10 s wysyła klik przy każdym `repeat` — ten sam mechanizm ma dziś OK na play/pauzie i następnym odcinku, a ←/→ na osi też przewija przy `repeat`; guard to nowa gałąź bez wskazanej szkody (powtarzane przewijanie przy trzymaniu OK jest raczej pożądane); do oceny na odbiorze na UM760.
  - `[low]` `[reject]` Blind Hunter: symulator nie ma osobnego scenariusza OK na przycisku przewijania — OK idzie ogólną gałęzią `barClicks`, a zachowanie sterownika pokrywają testy `web/`; osobny scenariusz to dodatkowa złożoność bez wskazanej szkody.
  - `[low]` `[reject]` Blind Hunter: nowy test kolejności powiela częściowo zmieniony test W10 — dubel jest jawny (jeden bada `ROW`, drugi kolejność W10 w obie strony z wynikami `ring`/`none`); bez szkody.
  - `[low]` `[reject]` Blind Hunter: luki obok nowego kodu (fixture `watch-skip-intro`/film, D3 dla ukrytego przycisku przewijania, `liveRing` po przerysowaniu) — logika jest ogólna dla slotów i pokryta testami innych slotów; brak wskazanej ścieżki, która różni sloty przewijania od pozostałych.
  - `[low]` `[reject]` Edge Case Hunter: OK z `repeat` na przycisku przewijania nie ma guardu — jak wyżej.
  - `[false]` `[reject]` Edge Case Hunter: klik bez efektu (przycisk nieaktywny albo początek/koniec filmu) i tak wchodzi do pamięci — to samo robią play/pauza i następny odcinek (D1 „przycisk, który coś zrobił”, w `barAction` zależy od wywołania, nie od skutku); zgodne z W1/D1.
  - `[false]` `[reject]` Edge Case Hunter: limit kroku (5) „6” bez zapasu — limit liczy dokładnie przyciski do `control-audio-subtitle`, jak stary 5; dodatkowy przycisk z ringiem zmieniłby W10 i wymagałby zmiany limitu tak samo.
  - `[none]` `[reject]` Verification Gap Reviewer: brak luk; uwaga „Other findings” o duplikacie testów — jak wyżej, bez szkody.
  - `[none]` `[reject]` Intent Alignment Auditor (opis, bez rekomendacji): implementuje czytanie R2 (sterownik + narzędzia kroku 14 i symulator); granice: prawdziwy DOM Netflixa niesprawdzony (live checks off), EXPERIENCE W10 zmieniony wcześniej w 6e8b97f, architektura nie — to samo co wpis `deferred`.
  - `[none]` `[reject]` Intent Alignment Auditor: `watch-keys.test.ts` nie jest w diffie, więc przechodzi bez zmian — potwierdzone: `npm test` zielony (61 plików, 2434 testy).
  - `[none]` `[reject]` Intent Alignment Auditor: test „brakujący przycisk bez ringu jest pomijany” przemianowany na „a button that is not shown is not walked to” — nowe testy „W10 (backlog-28)” pokrywają pominięcie −10 s (usunięty, `visibility: hidden`) i obu przycisków.

## Design Notes

- Decyzja 2026-12-02 (auto): OK na −10 s/+10 s idzie tą samą gałęzią co play/pauza i „Następny odcinek” (`element.click()`, `remember`, `'player'`). Powód: W1 „OK działa jak klik” i D1 „przycisk, który coś zrobił, to użycie”, więc ↓ dla tego tytułu wraca na przycisk przewijania. Ring zostaje sam: klik nie przerysowuje przycisku, a gdy Netflix go przerysuje, `liveRing` wraca na ten sam slot.
- Decyzja 2026-12-02 (auto): plan obejmuje krok 14 live checku `check-netflix-dpad` i jego symulator. Powód: `Get-BarSlot` daje −1 dla przycisków przewijania, więc pierwszy live check po włączeniu przełącznika padłby w krokach (2) i (5). To nie jest uruchomienie live checku: dowodem jest `-SelfTest`.
- Decyzja 2026-12-02 (auto): oczekiwanie „bez play/pauzy pierwszy przycisk rzędu” w `watch-bar-memory.test.ts:270` i `watch-timeline.test.ts:218` zmienia się z `control-volume-high` na `control-back10`. Powód: reguła D3/`row[0]` się nie zmienia; zmienia się tylko pierwszy przycisk rzędu według W10.
- Założenie (ticket, Notes): Netflix przewija na niezaufany klik (pomiar 13.1, punkt 6). Na tej maszynie nie da się tego sprawdzić (live checks off); to część odbioru na UM760.

## Verification

Maszyna planu: ALDER (`B760 Pro RS/D4`). Każde polecenie: zapisać w planie polecenie, kod wyjścia i commit; pełne wyjście `npm test` i `dotnet test` do pliku logu z briefu etapu dev.

**Commands:**
- `cd web; npm ci` -- expected: kod 0.
- `cd web; npm run contracts` -- expected: kod 0 (eksport schematów przez `dotnet test --filter Category=SchemaExport` i generowanie typów).
- `cd web; npx vitest run page/drivers/netflix/watch-bar.test.ts` na starym `SLOTS` (przed zmianą kodu) -- expected: czerwony nowy test kolejności, asercja `toEqual`; zapisać nazwę i komunikat.
- `cd web; npm run typecheck` -- expected: kod 0.
- `cd web; npm test` -- expected: kod 0, w tym `watch-bar.test.ts`, `watch-bar-memory.test.ts`, `watch-panels.test.ts`, `watch-panel.test.ts`, `watch-timeline.test.ts`, `watch-volume.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts`, `action-target.test.ts`, `watch-bar-fixtures.test.ts`, `watch-keys.test.ts`.
- `dotnet test --filter "Category!=Desktop"` (raz, z katalogu głównego repo) -- expected: kod 0.
- `cd web; npm run build:page` -- expected: kod 0, bundle zbudowany.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -SelfTest` -- expected: kod 0 (self-test, nie live check; nie startuje aplikacji, Edge ani Netflixa).

**Live (not-applicable: live checks off):**
- Prawdziwy Netflix na UM760: ↓ na `/watch`, → przez cały rząd; ring kolejno play/pauza, −10 s, +10 s, głośność, następny odcinek, odcinki, dźwięk i napisy, prędkość; OK na −10 s i +10 s przewija o 10 s, ring zostaje, pasek chowa się 5 s po ostatnim klawiszu -- `not-applicable`, powód `live checks off`; część odbioru (`fp-acceptance`).
- `tools/check-netflix-dpad.ps1` krok 14 na prawdziwym Netflixie -- `not-applicable`, powód `live checks off`.

### Wyniki etapu dev (2026-12-02, maszyna ALDER)

Maszyna: `ALDER` / `B760 Pro RS/D4`. Commit kodu i testów: `110c7af318e4822393261f2132d5debff010ca18` (baza `6e8b97f`). Logi w `%TEMP%\mediastation-briefs\backlog-28-dev-*.log`. Polecenia „uruchomione na” — drzewo robocze nad `6e8b97f` (wcześniejsze) albo `110c7af` (ostatnie). Zmiana po przeglądzie to jedna nazwa testu (patch), więc `typecheck` i `npm test` powtórzone na drzewie równym `110c7af`.

- `cd web; npm ci` → kod 0 (`6e8b97f`).
- `cd web; npm run contracts` → kod 0 (`6e8b97f`).
- Czerwony przebieg: `cd web; npx vitest run page/drivers/netflix/watch-bar.test.ts` na starym `SLOTS` z nowymi testami → kod 1, 7 czerwonych z 45 (log `backlog-28-dev-red.log`). Test kolejności z AC5: „W10 (backlog-28): the seek buttons have a ring > → walks play/pause, −10 s, +10 s, volume, next episode, episodes, audio and subtitles, speed; the eighth → is `none`; ← walks it back”, `AssertionError: expected [ 'control-play-pause-play', …(8) ] to deeply equal [ 'control-play-pause-play', …(8) ]` (`-` `control-back10`, `-` `control-forward10`; zamiast nich `+` `control-speed` pod koniec). Inne czerwone: „← from the volume goes through +10 s and −10 s…” (`expected [ 'control-play-pause-play' ] to deeply equal [ 'control-forward10' ]`), „OK on −10 s” / „OK on +10 s” (`expected [ 'control-speed' ] to deeply equal [ 'control-back10' ]` / `[ 'control-forward10' ]`), dwa testy „a title without the −10 s button” (`expected [ 'control-volume-high' ] to deeply equal [ 'control-forward10' ]`) i zmieniony W10 „→ goes to the next button of the row…” (`expected 'none' to be 'ring'`). Wszystkie to asercje `expect`, nie błędy kompilacji.
- `cd web; npm run typecheck` → kod 0 (`6e8b97f` + zmiany; po przeglądzie ponownie na `110c7af`, kod 0).
- `cd web; npm test` → kod 0, 61 plików, 2434 testów, w tym wszystkie pliki z listy; log `backlog-28-dev-test-1.log` (pierwszy przebieg) i `backlog-28-dev-test-3.log` (na `110c7af`). Czerwonych testów brak.
- `dotnet test --filter "Category!=Desktop"` (raz, z katalogu głównego) → kod 0, 5714 testów, 0 nieudanych; log `backlog-28-dev-test-2.log` (drzewo nad `6e8b97f`: pliki `web/` i `tools/` w trakcie; C# bez zmian).
- `cd web; npm run build:page` → kod 0, `web/page/dist/runtime.js` zbudowany.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1 -SelfTest` → kod 0, `SELFTEST PASS: check-netflix-dpad: 439 cases in 5 test scripts` (`110c7af`).
- Merge checks `tools/` (`workflow.merge_checks`): `check-watch-keys-prompt.ps1` (5.1) → kod 0, `All watch-keys prompt cases passed.`; `check-dpad-verdict.ps1` → kod 0 po usunięciu „−” z komentarza (pierwszy przebieg kod 1: `steps-14-watch-panel.ps1 is not ASCII`, naprawione przed commitem); `check-dpad-title-steps.ps1` → kod 0; `check-dpad-login-step.ps1` → kod 0; `check-run-entries.ps1` (5.1 i pwsh 7) → kod 0; `run-all-check-selftests.ps1` (5.1 i pwsh 7) → kod 0, `SELFTESTS PASS: 25 checks x 2 editions + node --test (2 files)` w obu.
- **Czerwone:** `check-checks-module.ps1` (5.1 i pwsh 7) → kod 1, jedyny problem `FAIL fetch-interceptor-live: Start-FetchInterceptor: not ready within 15 s on port 9228 … no single page target on port 9228` (case startuje headless Edge z własnym profilem testowym; `FAILED: 1 problem(s)` w obu). Diff nie dotyka modułu, `Start-FetchInterceptor` ani `check-checks-module.ps1`; nie powtarzałem, żeby nie startować Edge drugi raz. Do decyzji Ticket Leada (DW lub powtórka z działającym Edge).

**Live (not-applicable: live checks off):** prawdziwy Netflix na UM760 (cały rząd, OK na −10 s i +10 s) i krok 14 `check-netflix-dpad` na prawdziwym Netflixie — `not-applicable`, powód `live checks off`; część odbioru (`fp-acceptance`). Makieta `mockups/key-netflix-watch-bar.html` nie pokazuje ringu na −10 s/+10 s — nieedytowana, patrz `Open` w handoffie.

## Auto Run Result

- 2026-12-02, etap dev (`bmad-build-auto`, route `full`, maszyna ALDER). Status: `built`.
- Zmiana: ring D-pad chodzi przez −10 s i +10 s (`SLOTS`), OK na nich to niezaufany klik z pamięcią użycia i wynikiem `player`; testy, krok 14 `check-netflix-dpad` i symulator w nowym rzędzie ośmiu przycisków. Pliki: `web/page/drivers/netflix/watch-bar-controller.ts` (sedno), dziewięć plików testów w `web/page/drivers/netflix/`, `tools/check-netflix-dpad/steps-14-watch-panel.ps1`, `steps-14-watch-keys.ps1`, `tools/check-watch-keys-prompt.ps1`.
- Przegląd (`thorough`, cztery soczewki): patche 1 (low: nazwa testu), odroczone 1 (low: tekst architektury „Ruch po pasku (W1, W10)” nadal bez ringu na przyciskach przewijania; wpis w `deferred`), odrzucone: 7 low/false z powodami w dzienniku wyżej, 4 uwagi opisowe. `followup_review_recommended: false` (zero patchy high, zero medium).
- Weryfikacja: polecenia i kody wyżej; wszystkie zielone poza `check-checks-module.ps1` (`fetch-interceptor-live`, headless Edge), niezwiązanym z diffem.
- Ryzyka resztkowe: (1) Netflix przewija na niezaufany klik — założenie z ticketu, niesprawdzone (live checks off); (2) trzymane OK na przycisku przewijania klika przy każdym `repeat` jak dziś play/pauza — do oceny na odbiorze; (3) architektura i makieta nadal opisują stary rząd.

## Auto Run Result — etap plan

- 2026-12-02, etap plan (`bmad-build-auto`, route `full`, „Halt after planning.”), maszyna ALDER. Status: `ready-for-dev`. Blocking condition: brak.
- Baza sprawdzona: `git merge-base --is-ancestor 6e8b97fdcd94beba40d7e90957b63e5388f399e6 HEAD` → 0. Drzewo czyste po `git add --refresh -- .`.
- Etap plan nie uruchamiał testów ani buildów (worktree nie ma `web/node_modules`; plan nie pisze kodu). Pierwszy przebieg testów i czerwony test należą do etapu dev.
