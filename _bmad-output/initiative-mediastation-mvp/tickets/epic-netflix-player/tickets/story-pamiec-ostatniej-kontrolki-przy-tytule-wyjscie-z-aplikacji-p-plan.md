---
title: 'Pamięć ostatniej kontrolki przy tytule, wyjście z aplikacji przy pasku (W8) i J5 przez pasek od początku do końca'
type: 'feature'
ticket: '9'
created: '2026-11-28'
status: built
baseline_revision: '8b3f1a5c3bce6d63772165ae92657e228b5a5559'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po 13.8 ↓ zawsze stawia ring na play/pauzie, więc napisy są za każdym razem kilka klawiszy od oglądania (J5 krok 6). `onPause` zamyka tylko panel: pasek z ringiem zostaje po wyjściu z aplikacji, a W8 każe wracać bez paska i ringu. Żywe kontrole nie sprawdzają pamięci ani Home przy pasku.

**Approach:** Kontroler paska pamięta ostatnio użytą kontrolkę (slot albo oś czasu) z kluczem tytułu, w pamięci modułu strony. ↓ stawia ring na niej, a bez niej na play/pauzie. `onPause` dodatkowo woła `dropBar`. Krok 14c kontroli D-pada dostaje część J5 z pamięcią, a kontrola pauzy dostaje krok 5b: Home przy pokazanym pasku.

## Boundaries & Constraints

**Always:**
- Klucz tytułu (D2): `playbackInfo` drivera, `seriesId ?? videoId` (film: jego id, odcinek: id serialu). Klucz `null` → bez zapisu i bez użycia pamięci.
- Pamięć to zmienna modułu `watch-bar-controller.ts`, bez `localStorage`, `sessionStorage`, logu i faktu (AD-13). Czyszczą ją: inny klucz tytułu, wyjście z `watch` (`resetBar`) i nowy dokument (przeładowanie). `onPause`, Back, nakładka i schowanie paska jej nie czyszczą.
- Użycie (D1): OK na przycisku rzędu z wynikiem `player` albo `panel` zapisuje jego slot. ←/→ i OK na osi z wynikiem `player` (także z `repeat`) zapisują `timeline`. Ruch ringu, ↑/↓ między poziomami, Back i ↓ niczego nie zapisują.
- ↓ z pamięcią (D3): ring na zapamiętanej kontrolce. Gdy pasek pokazuje przyciski, ale nie tę kontrolkę, ring idzie na play/pauzę, a bez niej na pierwszy przycisk rzędu. Gdy pasek jeszcze się nie pokazał, ↓ czeka jak dziś (`pending`, 2,5 s). Ring na osi z pamięci: ↓ z osi wraca na play/pauzę (`rowSlot` domyślny).
- `onPause` (W8, AD-6 „Schowanie”): `giveUpOpening`, `closeOpenPanels`, `dropPanelRing`, potem `dropBar`. Bez ruchu paska po `onPause`. OK po powrocie to gałąź oglądania (`video.play()` bez klawisza).
- Back z panelu (`showBar` ze slotem panelu, W5) działa jak dziś, bez reguły zastępczej z D3.
- Łańcuch W6, zaufane klawisze AD-1 (`Space`, `ArrowLeft`, `ArrowRight`) i kontrakt Core bez zmian.
- Zachowaj CRLF. Commity po ścieżkach, po angielsku; kod i komentarze po angielsku.
- Żywe przebiegi w granicach konta epiki (Notes 2026-11-27): kopia profilu albo kafelek kontroli, tytuł tylko z `progress-card`, pauza i powrót pozycji na końcu.

**Never:**
- Na żywo: bez OK na `control-next`, na pozycjach paneli i na osi czasu; bez kliku przycisku pominięcia.
- Bez zapisu klucza tytułu albo `data-uia` z pamięci do logu i dowodów (tylko `data-uia` ringu, liczby i wartości logiczne).
- Bez nowej wartości `PageActionTarget`, metody CDP, zmiany `runtime/`, `PROMPTS`, `OVERLAY_MAIN`.
- Nie dotykaj `config\`, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów, `hitl`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Bez pamięci | nowy tytuł, ↓ | ring na play/pauzie, `ring` | — |
| Pamięć przycisku | OK na `control-audio-subtitle` (`panel`), Back, Back, ↓ | ring od razu na `control-audio-subtitle`, `ring` | przycisku nie ma przy pokazanym pasku → play/pauza, bez niej pierwszy przycisk |
| Pamięć osi | → na osi (`player`), Back, ↓ | ring zewnętrzny na `timeline`; ↓ → play/pauza | osi nie ma przy pokazanym pasku → play/pauza |
| Ruch to nie użycie | ← / → w rzędzie, ↑ na oś i ↓ z osi, potem Back, ↓ | ring na kontrolce sprzed ruchu (z pamięci albo play/pauza) | — |
| Nieudane otwarcie | OK na przycisku panelu daje `none` | pamięć bez zmiany | — |
| Inny tytuł | pamięć przy tytule A, model gra tytuł B, ↓ | play/pauza; pamięć A skasowana (powrót A też play/pauza) | — |
| Ten sam serial | pamięć przy odcinku 1, następny odcinek tego serialu (`seriesId` ten sam) | pamięć zostaje | — |
| Wyjście z `watch` | pamięć, `screen` `browse`, potem ten sam tytuł | ↓ → play/pauza | — |
| Nowy dokument | pamięć, `vi.resetModules()` i nowy import runtime na tym samym tytule | ↓ → play/pauza; 0 wywołań `Storage.setItem` w całym teście | — |
| Klucz `null` | brak modelu odtwarzacza | ↓ → play/pauza; użycie nic nie zapisuje | — |
| `onPause` przy pasku | ring na przycisku rzędu, `pause` | 0 ringów od razu; 0 ruchów wskaźnika po `pause` przez 3 s; OK → `player` przez `video.play()`, 0 `trustedKey` | — |
| `onPause` przy `pending` | ↓ przed pokazaniem przycisków, `pause` | przyciski pokazane później nie dostają ringu | — |
| `onPause` przy panelu | panel otwarty, `pause` | zdarzenia opuszczenia jak dziś (13.7), 0 ringów, 0 ruchów; pamięć zostaje | — |
| Powrót po `onPause` | pamięć `control-audio-subtitle`, `pause`, ↓ | ring na `control-audio-subtitle` | — |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; polecenie z AGENTS.md). Pliki `web/`, `tools/` i dokumenty mają CRLF.

Driver Netflixa (`web/page/drivers/netflix/`):
- `watch-bar-controller.ts` -- nowy stan `memory: { title: string; slot: BarSlot | 'timeline' } | null`. `showBar` l. 133: slot może być `'timeline'` (oś przez `timelineShown` l. 69), a `pending` dostaje pole `fallback` (tylko ↓ z pamięci, D3). Rozstrzyganie `pending` w `barAction` l. 157 i `syncBar` l. 242 jedną funkcją (slot, oś, zastępstwo). `barAction` l. 152: nowy parametr `title: string | null`; zapis użycia przy OK w rzędzie l. 189–196 i przy `timelineKey` l. 200. Nowy eksport `rememberedSlot(title)`: slot z pamięci albo `'play-pause'`, inny tytuł kasuje pamięć. `resetBar` l. 270 czyści pamięć; `dropBar` l. 264 i `clearState` l. 257 jej nie czyszczą. Nagłówek l. 1–5: pamięć i W8.
- `driver.ts` -- nowa funkcja `titleKey(document)`: `netflixDriver.playbackInfo({ document, location: document.location })`, `seriesId ?? videoId`, inaczej `null`. L. 598: `barAction(..., titleKey(document))`; l. 599: `showBar(document, focus, rememberedSlot(titleKey(document)), true)`, gdzie czwarty parametr `fallback: boolean` (domyślnie `false`) włącza zastępstwo z D3; Back z panelu l. 757 woła `showBar` bez niego. `onPause` l. 790: `dropBar(focus)` na końcu; komentarz l. 789. Nagłówek l. 10–16: pamięć.
- Fixture modelu: `player-model.fixture.ts` (`playingModel`, `show`, `movie`, `SERIES_ID`, `EPISODE_ID`, `FILM_ID`); wzór ustawienia `window.netflix` w `playback.test.ts` l. 28–42.

Testy Vitest (CRLF; wzór harnessu `watch-bar.test.ts` l. 1–80: cały runtime, `deliver`, tik, fałszywy zegar, makieta paska):
- Nowy `watch-bar-memory.test.ts` na `watch-bar.html` z modelem odtwarzacza: każdy wiersz macierzy; nasłuch `pointermove` na `player` po `pause`; szpieg `Storage.prototype.setItem`.
- `watch-panel.test.ts` l. 762–765: komentarz „onPause does not touch it until ticket 13.9” i czekanie `BAR_RING_MS` zastąp asercją 0 ringów zaraz po `pause`. `check-watch-panel.test.ts`, `check-watch-prompt.test.ts`: dostosuj, gdy test pada przez nowy `dropBar` w `onPause` albo nowe kroki kontroli.

Kontrola D-pada, krok 14c (D4):
- `tools/check-netflix-dpad/steps-14-watch-panel.ps1` -- `Test-WatchPanel` po (8) l. 361–386: (8b) i (8c); po (9) l. 395–413 wywołanie (31)–(32). Nagłówek l. 1–8. Użyj `Send-WatchBack` l. 28, `Get-WatchProbe`, `Assert-NoWatchPrompt`, `Stop-WatchPanel`, `Press-WatchKeyDom` (`steps-14-watch-keys.ps1` l. 115–185).
- `tools/check-netflix-dpad/steps-14-watch-levels.ps1` -- nowa `Test-WatchMemory` dla (31)–(32); nagłówek l. 1–5.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- opis kroku 14c l. 36–89: (8b), (8c), (31), (32).
- `tools/check-watch-keys-prompt.ps1` -- symulowany odtwarzacz z pamięcią i `onPause`, przypadki zatrzymań nowych części.
- `tools/check-dpad-verdict.ps1` wymaga od `tools/check-netflix-dpad.ps1` i plików `tools/check-netflix-dpad/`: najwyżej 600 linii, ASCII bez BOM (dziś `steps-14-watch-panel.ps1` 414, `steps-14-watch-levels.ps1` 264). `tools/check-netflix-pause.ps1` też jest ASCII.

Kontrola pauzy (D5):
- `tools/check-netflix-pause.ps1` -- krok 5b między l. 2323 a l. 2325 (po „the next two OKs”, wideo gra). `$ProbeExpression` l. 1784: `rings`, `ringUia`, `barShown` według reguł `$WatchProbeTemplate` (`tools/check-netflix-dpad/page-expressions.ps1` l. 288–303); CSS ringu z `web/page/runtime/focus.ts` regexem jak `tools/check-netflix-dpad.ps1` l. 440–443. Nowa `Get-BarHomeProblems` obok `Get-HomeProblems` l. 165, przypadki w `Invoke-SelfTest` l. 862. Opis kroku w pomocy l. 22–83 i lista kroków. `Send-Key` z `$vks['down']` l. 2104, `Wait-Hidden` l. 2009, `Resume-FromTile` l. 2018.

Dokumenty:
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` l. 219 -- „Stan kodu (wpis 13.9, …)” za zdaniem stanu 13.8: pamięć, klucz z D2, `onPause` woła `dropBar`.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` l. 200 -- „Stan drivera”: zdanie „Pamięć ostatniej kontrolki (W1) dodaje wpis 13.9 …” zastąp stanem po 13.9.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` DW-198 l. 2061–2074 -- `Update 2026-11-28 (auto), Dev 13.9` i `status: done 2026-11-28` z `resolution` (D6). Plik ma mieszane końce linii: edytuj bez normalizacji.
- Świeży worktree: `web/node_modules` może nie istnieć, więc najpierw `npm ci` w `web/`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/watch-bar-controller.ts`, `web/page/drivers/netflix/driver.ts` -- pamięć według D1–D3, klucz według D2, `dropBar` w `onPause` -- W1, W8, AD-6 „Schowanie”.
- [ ] `web/page/drivers/netflix/watch-bar-memory.test.ts`, `watch-panel.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts` -- przypadki każdego wiersza macierzy z fałszywym zegarem -- dowód na fixture'ach.
- [ ] `tools/check-netflix-dpad/steps-14-watch-panel.ps1`, `tools/check-netflix-dpad/steps-14-watch-levels.ps1`, `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `tools/check-watch-keys-prompt.ps1` -- krok 14c według D4 i self-test -- J5, verify wpisu.
- [ ] `tools/check-netflix-pause.ps1` -- krok 5b według D5, `Get-BarHomeProblems` z przypadkami self-testu -- W8, verify wpisu.
- [ ] Żywy przebieg w dev (raz każda, D7): po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`. W Implementation Notes: maszyna, kody wyjścia, katalogi dowodów, rekordy z D4 i D5, czerwone kroki z D8.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- stan kodu i DW-198 według Code Map i D6 -- opis zgodny z kodem.

**Acceptance Criteria:**
- Given gałąź po zmianach, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then każde kończy się kodem 0, a wypis Vitest ma przypadki każdego wiersza macierzy w `watch-bar-memory.test.ts`.
- Given chwilowe usunięcie zapisu użycia z `barAction` albo `dropBar` z `onPause`, when `npm test`, then przypadki pamięci albo `onPause` dają FAIL; po cofnięciu PASS.
- Given gałąź po zmianach, when biegną `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` i `tools/check-netflix-pause.ps1 -SelfTest`, then każdy kończy się kodem 0.
- Given aplikacja z gałęzi na bieżącej maszynie, when biegnie `tools/check-netflix-dpad.ps1`, then kod 0 albo tylko czerwony krok z D8, a dowody mają rekordy `watch-keys-j5-bar-back` (0 ringów, `handled: true`, bez nowego `pageScreen`), `watch-keys-j5-memory` (`ringUia` `control-audio-subtitle`, `[ring]`), `watch-keys-memory-timeline` (`ringUia` `timeline`, `[ring]`) i `watch-keys-memory-back` (0 ringów); `panelStopped`, `nextStopped`, `volumeStopped`, `timelineStopped` 0.
- Given aplikacja z gałęzi, when biegnie `tools/check-netflix-pause.ps1`, then kod 0 albo tylko czerwony krok z D8, a rekord `bar-home` ma: ring na `control-play-pause-*` i `barShown` true przed Home, `pauseResolved {paused}`, 0 ringów w każdej próbce po powrocie, `barShown` false w ostatniej, a OK wznawia (`paused` false, `t` rośnie, 0 nowych `trustedKeyDispatched`).
- Given aplikacja z gałęzi, when biegnie `tools/check-smoke.ps1`, then kod 0.
- Given `git diff --stat 8b3f1a5c3bce6d63772165ae92657e228b5a5559`, when czytasz liczby linii, then każdy plik pokazuje tylko zmienione linie (CRLF), a `web/page/runtime/`, `src/` i `config\` nie są na liście.

## Implementation Notes

Etap dev (Dev 13.9), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; polecenie z AGENTS.md). Baseline `8b3f1a5c3bce6d63772165ae92657e228b5a5559`.

**Kod (D1-D3).** `watch-bar-controller.ts`: zmienna modułu `memory { title, slot }` (slot przycisku rzędu albo `timeline`), `remember()` przy OK na przycisku z wynikiem `player` albo `panel` i przy ←/→/OK na osi z wynikiem `player`; nowy eksport `rememberedSlot(title)` (inny tytuł kasuje pamięć); `barTarget()` rozstrzyga cel (slot, oś, zastępstwo play/pauza, potem pierwszy przycisk) i służy `showBar`, `barAction` (gałąź `pending`) i `syncBar`; `pending` ma pole `fallback`; `showBar` przyjmuje `slot` także `'timeline'`, czwarty parametr `fallback` i zeruje `rowSlot` (↓ z osi z pamięci wraca na play/pauzę); `resetBar` czyści pamięć, a `dropBar` i `clearState` jej nie czyszczą. `driver.ts`: `titleKey(document)` = `seriesId ?? videoId` z `netflixDriver.playbackInfo`, liczony tylko tam, gdzie pasek go potrzebuje (↓ i klawisze paska); `onPause` woła `dropBar` na końcu.

**Decyzje dev (auto).** (1) Parametr `title` jest ostatnim parametrem `barAction`, `timelineKey` dostaje go dalej. (2) Wynik `player` z osi liczy się jako użycie tylko, gdy `player(key)` go zwrócił; klawisz, którego odtwarzacz nie wziął, niczego nie zapisuje. (3) Test „Nieudane otwarcie" (wiersz macierzy) używa drugiego OK na innym przycisku panelu w czasie zamykania poprzedniego panelu (`panelClosing`), bo ←/→ w czasie otwierania porzuca otwarcie, więc ten sam wynik `none` z otwarcia nie wychodzi.

**Testy Vitest.** Nowy `watch-bar-memory.test.ts` (23 przypadki, każdy wiersz macierzy; szpieg `Storage.prototype.setItem` = 0 wywołań). `watch-panel.test.ts` l. 762: zamiast czekania `BAR_RING_MS` asercja 0 ringów zaraz po `pause`. Mutacje (AC 2): bez `remember` 11 przypadków FAIL, bez `dropBar` w `onPause` 4 przypadki FAIL; po cofnięciu PASS. `check-watch-panel.test.ts` i `check-watch-prompt.test.ts` nie wymagały zmian.

**Kontrole (D4, D5).** `steps-14-watch-panel.ps1`: (8b) Back i (8c) ↓ po (8), wywołanie `Test-WatchMemory` po (9); `steps-14-watch-levels.ps1`: `Test-WatchMemory` ((31) ↓ na `timeline`, (32) Back); opis kroku w `steps-14-watch-keys.ps1`; symulator `check-watch-keys-prompt.ps1` ma pamięć (`memory`, `memoryOff`, `memoryTimelineOff`), nowe przypadki `bar-ring-stays-at-end`, `memory-not-kept`, `memory-timeline-not-kept`, `memory-back-ring-stays`, a liczby Backów istniejących przypadków wzrosły o 2 po (8b) i (32). `check-netflix-pause.ps1`: `Get-BarHomeProblems` (12 przypadków self-testu), `Get-BarProbe` (ring z `focus.ts`, `barShown` z reguł `$WatchProbeTemplate`), krok 5b, pola `barHomeRan` i `barHome` w `summary`, zdanie w werdykcie. Pliki `tools/` bez znaków spoza ASCII (poza jednym wierszem, który już był w `check-netflix-pause.ps1`), `steps-14-*` 450, 307 i 461 linii (limit 600).

**Dokumenty (D6).** Architektura (stan kodu wpisu 13.9), EXPERIENCE (Stan drivera po 13.9), DW-198 `Update` i `status: done 2026-11-28` z `resolution`.

**Weryfikacja (komendy z wynikami; wszystko na gałęzi po zmianach, kod 0 jeśli nie napisano inaczej).**
- `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/`: 59 plików, 2329 testów.
- `tools/check-watch-keys-prompt.ps1`, `check-dpad-verdict.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`, `check-netflix-pause.ps1 -SelfTest` (280 przypadków): kod 0.
- `tools/run-all-check-selftests.ps1`: 24 kontrole x 2 edycje (5.1 i 7), 0 nieudanych przebiegów.
- `dotnet test MediaStation.slnx`: 5444, nieudanych 0, pominięto 1.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: kod 0 (przed ostatnią zmianą `titleKey` na leniwe liczenie; zmiana nie zmienia zachowania, Vitest po niej PASS).
- Żywo, UM760, `tools/check-netflix-dpad.ps1`, przebieg 1 (`netflix-dpad-evidence-20261128-185714`): kod 1, wyłącznie `[16] unexpected log warn: windowCommand` i `commandFailed` (`ShowShell` `ForegroundDenied` o 19:00:52, jednorazowa odmowa pierwszego planu przez system; spoza listy D8). Krok 14 bez problemu, rekordy: `watch-keys-j5-bar-back` (`handled` true, 0 ringów, 0 `pageScreen`, 0 zaufanych), `watch-keys-j5-memory` (`ringUia` `control-audio-subtitle`, 1 ring, `ring`), `watch-keys-memory-timeline` (`ringUia` `timeline`, `ring`), `watch-keys-memory-back` (0 ringów, `handled` true); `panelStopped`, `nextStopped`, `volumeStopped`, `timelineStopped` 0. Przebieg 2 (`netflix-dpad-evidence-20261128-190431`): kod 0, `VERDICT PASS`.
- Żywo, UM760, `tools/check-netflix-pause.ps1` (`netflix-pause-evidence-20261128-191105`): kod 0, `VERDICT PASS`; rekord `bar-home`: `ran` true, `ringBefore` `control-play-pause-pause`, `barShownBefore` true, `pauseResolved` `paused`, 10 próbek po powrocie, w każdej `paused` true i 0 ringów, `barShown` false w ostatnich 5, OK: `paused` false, `t` 277,91 do 278,46, 0 nowych `trustedKeyDispatched`.
- `--smoke netflix` (`tools/check-smoke.ps1`): nie uruchomiony w dev (należy do etapu weryfikacji, D7).

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 26 findings — high 0, medium 3, low 13, false 6, maybe-false 1 (Blind Hunter 14, Edge Case Hunter 9, Verification Gap 3, Intent Alignment 0: opis bez zaleceń); medium to jeden wpis (klucz `null`) z trzema wierszami
- findings:
  - `[low]` `[patch]` Blind: tekst architektury „moduł trzyma tylko czas ostatniego klawisza…" jest nieaktualny po 13.9 — poprawione zdanie i dodana pamięć (architecture-mediastation.md).
  - `[low]` `[reject]` Blind: styl ASD-STE100 dodanego akapitu architektury — akapit trzyma układ sąsiednich zdań „Stan kodu (wpis 13.x)"; zmiana stylu całego wiersza to poprawka dokumentu poza zakresem wpisu.
  - `[low]` `[patch]` Blind: EXPERIENCE nie mówi o czyszczeniu pamięci przy wyjściu z `watch`, o osi czasu jako zapamiętanej kontrolce ani o tym, że Home, Back i nakładka pamięci nie czyszczą — dopisane jedno zdanie.
  - `[low]` `[reject]` Blind: `rememberedSlot` czyta i kasuje pamięć przy innym tytule (nazwa jak getter) — komentarz nad funkcją mówi o kasowaniu, jedyny wołający to ↓; rozdzielenie na dwie funkcje dodaje powierzchnię bez zysku.
  - `[medium]` `[patch]` Blind, Edge, Gap (Other): klucz `null` (model odtwarzacza chwilowo brak) kasował pamięć tego samego tytułu — `rememberedSlot(null)` zwraca play/pauzę bez kasowania, `remember(null)` niczego nie zapisuje ani nie kasuje; test `a model missing for a moment` (PASS po łatce).
  - `[false]` `[reject]` Blind: zastępstwo play/pauzą zbyt wcześnie, gdy pasek pokazuje przyciski, ale jeszcze nie oś — D3 planu każe właśnie tak (przyciski pokazane, a kontrolki nie ma); na żywo ring stanął na `timeline` w (31).
  - `[false]` `[reject]` Blind: `showBar` zeruje `rowSlot` także przy Back z panelu — `rowSlot` ma znaczenie tylko po ↑, a ↑ go zawsze nadpisuje; zerowanie nie zmienia żadnej ścieżki.
  - `[low]` `[reject]` Blind: kroki (8b)/(8c) nie czytają liczników straży — liczniki są łączne od wejścia straży, a kolejne Back ((9), (32)) czytają te same wartości i dają problem.
  - `[low]` `[reject]` Blind: krok 5b nie sprząta paska po porażce `down` — ring i pasek schodzą po 6 s, a krok 6 (Home) zdejmuje je przez `onPause`; drugi punkt (zależność od `$HoldSeconds`) to stała 5 s, nie parametr.
  - `[low]` `[patch]` Blind: luki testów (oś czasu OK, inne przyciski, nakładka, `pending` z osią, model chwilowo brak) — dodane przypadki `pending` z zastępstwem (tik, klawisz, oś) i model chwilowo brak; reszta wierszy (OK na osi, inne sloty, nakładka) nie dodaje nowej gałęzi kodu.
  - `[false]` `[reject]` Blind: nieużywany import `BAR_RING_MS` w `watch-panel.test.ts` — import jest używany w l. 680 i 699; `typecheck` kod 0.
  - `[low]` `[reject]` Blind: sztywne liczby `backs.Count` w symulatorze — to konwencja pliku (każdy przypadek liczy Backi do swojego zatrzymania); stała zasłaniałaby, który Back zatrzymał krok.
  - `[false]` `[reject]` Blind: DW-198 zamknięte za wcześnie — plan D6 i `verify` wpisu zezwalają na `status: done` z `resolution`; format `resolution:` jest w pliku (DW z 2026-11-11).
  - `[low]` `[reject]` Blind: `titleKey` liczony przy każdym klawiszu — już leniwy (tylko ↓ i klawisze paska); koszt jednego odczytu modelu na klawisz paska jest pomijalny.
  - `[medium]` `[patch]` Edge: klucz `null` kasuje pamięć — ta sama łatka co wyżej.
  - `[low]` `[reject]` Edge: odcinek bez `seriesId` dostaje klucz `videoId` (zmienia się z odcinkiem) — D2 planu; `playbackInfo` daje `seriesId` z `video.id` dla każdego serialu w pomiarze 12.4.
  - `[low]` `[reject]` Edge: `titleKey` na każdym powtórzeniu klawisza — jak wyżej.
  - `[maybe-false]` `[reject]` Edge: wyjątek w `closeOpenPanels` lub `dropPanelRing` pomija `dropBar` w `onPause` — nie pokazano ścieżki, która rzuca (funkcje czytają DOM bez rzucania), a kolejność wyznacza plan i AD-6; poprawka to restrukturyzacja bez dowodu, a gdyby się sprawdziło, byłoby najwyżej `low` (ring schodzi sam po 6 s).
  - `[false]` `[reject]` Edge: zastępstwo od razu przy częściowo narysowanym pasku — jak wyżej (D3).
  - `[low]` `[reject]` Edge: oś pokazana bez przycisków rzędu — Netflix pokazuje oba w jednym kontenerze (pomiar 13.1); guard dodałby gałąź bez dowodu na wystąpienie.
  - `[low]` `[reject]` Edge: pamięć `next` + ↓ + OK przechodzi do następnego odcinka — to definicja W1 („kontrolka użyta ostatnio"); każdy OK to osobny klawisz użytkownika, a na żywo `control-next` nie jest naciskany.
  - `[low]` `[reject]` Edge: `bar-home` nie ma powodu, gdy `Stop-NotApplicable` zadziała po Home — wtedy werdykt to „nie dotyczy" z własnym powodem, a `barHomeRan` zostaje false.
  - `[false]` `[reject]` Edge: pliki `check-watch-panel.test.ts` i `check-watch-prompt.test.ts` nie są w diffie — Code Map każe je dostosować tylko, gdy test pada; oba przechodzą bez zmian (`npm test` 2333).
  - `[low]` `[patch]` Gap: `pending` z zastępstwem (tik, klawisz, oś czasu) bez testu — dodane 3 przypadki; mutacja `fallback: false` w `showBar` daje 3 FAIL, po cofnięciu PASS.
  - `[false]` `[reject]` Gap (Other): `showBar` zeruje `rowSlot` bez testu — jak wyżej (brak zmiany ścieżki).
  - `[medium]` `[patch]` Gap (Other): klucz `null` kasuje pamięć — ta sama łatka.

## Design Notes

**D1. Co to „użyta” kontrolka (2026-11-28 (auto), Plan 13.9).** W1 mówi „kontrolka użyta ostatnio”, a W10 i „Model” liczą oś czasu do kontrolek z ringiem. Użycie to klawisz, który coś zrobił na kontrolce: OK na przycisku rzędu (`player` albo `panel`) i ←/→ albo OK na osi (`player`). Ruch ringu nie jest użyciem, bo inaczej samo przejście przez głośność i następny odcinek (J5 krok 2) zmieniałoby pamięć. Krok suwaka i wybór w panelu to dalsze użycie tej samej kontrolki, więc zapis przy OK na przycisku wystarcza.

**D2. Klucz tytułu (2026-11-28 (auto)).** Wpis daje `playback.title` albo id tytułu. Dla odcinka `title` faktu to tytuł serialu, a `seriesId` to jego id, więc „tytuł” to film albo serial. Klucz to id (`seriesId ?? videoId`), bo tekst tytułu to treść (AD-13), a id jest stałe. Skutek: następny odcinek tego serialu zachowuje pamięć, inny film albo serial ją czyści.

**D3. Zastępstwo (2026-11-28 (auto)).** Zapamiętanej kontrolki może nie być przy pokazanym pasku (np. `control-next` na ostatnim odcinku). Wtedy ring idzie na play/pauzę (W1: „gdy takiej kontrolki nie ma, na play/pauzie”), a bez niej na pierwszy przycisk. Back z panelu zostaje przy regule W5 z 13.8 (ring na przycisku panelu w pierwszym tiku z przyciskiem), więc zastępstwo dotyczy tylko ↓.

**D4. Krok 14c: J5 z pamięcią (żywa kontrola).** (1)–(8) to już droga J5 krok 2 (↓, → przez głośność i następny odcinek do dźwięku i napisów, OK, Back), bez wyboru pozycji. Nowe: (8b) Back (`Send-WatchBack`, `-Settled` 0 ringów obu wariantów, 2 s): `handled: true`, 0 `pageScreen`, 0 zaufanych klawiszy, `t` i pauza bez zmian; (8c) ↓: w 3 s `ringUia` `control-audio-subtitle` (J5 krok 6), `[ring]`, 0 zaufanych. Potem (10)–(30) jak dziś, od ringu na `control-audio-subtitle`. Po (9): (31) ↓: `ringUia` `timeline` (ostatnie użycie to (28)–(29)), `[ring]`, 0 zaufanych, pauza bez zmian; (32) Back: w 2 s 0 ringów, `handled: true`, 0 `pageScreen`. Każdy błąd przed Back zatrzymuje krok znacznikiem `watch-panel:`. Rekordy: `watch-keys-j5-bar-back`, `watch-keys-j5-memory`, `watch-keys-memory-timeline`, `watch-keys-memory-back`; tylko `data-uia`, liczby i wartości logiczne.

**D5. Krok 5b kontroli pauzy: Home przy pokazanym pasku.** Po krokach 5 wideo gra. Widoczny przycisk pominięcia → krok pominięty (`barHomeRan` false z powodem w rekordzie, bez problemu), bo OK po powrocie kliknąłby go na koncie. Inaczej: ↓ (`$vks['down']`); w 3 s ring na `control-play-pause-*` i `barShown` true, a bez tego problem i krok bez Home. Home: `Wait-Hidden`, w 3 s `paused` true, `pauseResolved {paused}`. `Resume-FromTile`, potem próbki co 500 ms przez `$HoldSeconds`: `paused` true i 0 ringów w każdej, `barShown` false w ostatniej (Netflix chowa pasek 2,5 s po ostatnim ruchu, więc prawdziwy ruch myszy przy przywróceniu okna też zniknie). OK: w 5 s `paused` false, `t` rośnie, 0 nowych `trustedKeyDispatched`. Rekord `bar-home`, pole `barHomeRan` w `summary`. Krok 10 („`trustedKeyDispatched` tylko z kroku 5”) bez zmiany, bo 5b nie wysyła zaufanego klawisza.

**D6. DW-198 (2026-11-28 (auto)).** Po 13.9 cały zakres DW-198 (ring na kontrolkach odtwarzacza, OK otwiera panel) jest zbudowany: pasek i ruch (13.6), panele (13.7), głośność i oś czasu (13.8), pamięć i W8 (13.9). Prawdziwy pilot i wybór napisów to zbiorczy odbiór na UM760, a nie wpis rejestru. Dlatego `status: done 2026-11-28`.

**D7. Żywy przebieg w dev (2026-11-28 (auto)).** Brief i lekcja epiki każą uruchomić nowe części kontroli na żywo raz już w dev, a dodany krok skilla zostawia żywe kontrole etapowi weryfikacji. Plan bierze brief (jak 13.5–13.8): po jednym przebiegu `tools/check-netflix-dpad.ps1` i `tools/check-netflix-pause.ps1` w dev; pełny zestaw ze smoke w etapie weryfikacji.

**D8. Znane czerwone kroki bramek (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, wyłącznie `watch-keys-paused-left` (DW-156); `[16] unexpected log warn: inputHookReregistered` (DW-369); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255), a pierwszy przebieg z czerwonym 8e powtórz raz. Każdy inny problem to `fail`. Ekran `limit` daje „nie dotyczy” z powodem.

## Verification

**Commands:**
- `npm ci` w `web/` (świeży worktree) -- expected: kod 0.
- `npm run contracts`, potem `npm run typecheck`, potem `npm test` w `web/` -- expected: każde kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, to samo dla `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, oraz `tools/check-netflix-pause.ps1 -SelfTest` -- expected: każdy kod 0.
- `tools/run-all-check-selftests.ps1` w 5.1 i w `pwsh -NoProfile -File` -- expected: kod 0.
- `dotnet test MediaStation.slnx` -- expected: kod 0 (kontrakt Core bez zmian; bramka merge'a; znany flake DW-348 `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` tylko po porównaniu z `master`).
- `git diff --stat 8b3f1a5c3bce6d63772165ae92657e228b5a5559` -- expected: tylko pliki z Tasks i ten plan, bez pełnych przepisań (CRLF).

**Live (fp-verification stage):**
- Na bieżącej maszynie po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (krok 14c z D4), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` (krok 5b z D5), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (`--smoke netflix` na kopii profilu). Oczekiwane: kod 0 albo tylko czerwony krok z D8; `VERDICT`, katalogi dowodów i rekordy z D4 i D5 w planie.
- Inny tytuł, następny odcinek, przeładowanie strony, Alt+Tab, adopcja, wybudzenie, prawdziwy pilot i wybór napisów: na żywo nie dotyczy (zmiana tytułu i wybór napisów to działania na koncie poza granicami kontroli; Alt+Tab, adopcja i wybudzenie idą tą samą wiadomością `pause` co Home); sprawdza je Vitest, a J5 z pilotem idzie do zbiorczego odbioru na UM760.

## Auto Run Result

Status: built

### Etap dev (Dev 13.9)

Etap: dev (Dev 13.9), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: pamięć ostatniej kontrolki przy tytule (D1-D3), `onPause` woła `dropBar` (W8), krok 14c D-pada z J5 przez pasek i pamięcią ((8b), (8c), (31), (32)) i krok 5b kontroli pauzy (Home przy pasku) zbudowane i sprawdzone na żywo; dokumenty i DW-198 zaktualizowane. Szczegóły i komendy z wynikami: `## Implementation Notes`.

Pliki: `web/page/drivers/netflix/watch-bar-controller.ts` (pamięć, `rememberedSlot`, `barTarget`, `pending.fallback`), `driver.ts` (`titleKey`, `dropBar` w `onPause`), `watch-bar-memory.test.ts` (27 przypadków), `watch-panel.test.ts` (W8), `tools/check-netflix-dpad/steps-14-watch-{panel,levels,keys}.ps1`, `tools/check-watch-keys-prompt.ps1`, `tools/check-netflix-pause.ps1`, architektura, EXPERIENCE, `deferred-work.md` (DW-198 `done`), ten plan.

Przegląd (thorough, 4 soczewki, 26 uwag): łatki 5 wpisów (klucz `null` nie kasuje pamięci [medium], przypadki testu `pending` z zastępstwem i modelu chwilowo brak [low], poprawki tekstu architektury i EXPERIENCE [low x2]); odroczone 0; odrzucone 21, każda z powodem w `## Review Triage Log`. `followup_review_recommended`: `false` (0 high, 1 medium załatany).

Weryfikacja po łatkach: `npm run contracts`, `typecheck`, `npm test` (59 plików, 2333 testy) kod 0; `tools/check-watch-keys-prompt.ps1` kod 0. Przed łatkami: reszta z `## Implementation Notes` (self-testy narzędzi 5.1 i 7, `dotnet test` 5444 bez nieudanych, żywo D-pad kod 0 w 2. przebiegu, pauza kod 0).

Ryzyka resztkowe: (1) opublikowany `MediaStation.exe` z żywych przebiegów powstał przed łatkami (leniwy `titleKey`, klucz `null`); zmiany nie dotykają ścieżki z kluczem, a etap weryfikacji publikuje od nowa przed żywymi kontrolami (D7). (2) Pierwszy przebieg D-pada był czerwony na `[16] unexpected log warn: windowCommand` i `commandFailed` (`ShowShell` `ForegroundDenied`, jednorazowa odmowa pierwszego planu przez system w kroku sprzed 14); ten podpis nie jest na liście D8, drugi przebieg dał kod 0. Jeśli wróci w weryfikacji, to kandydat na osobny wpis DW, nie skutek tego wpisu (krok 14 i jego nowe rekordy były w obu przebiegach bez problemu). (3) `--smoke netflix` czeka na etap weryfikacji.

## Verification checks

### Attempt 1

Maszyna: UM760 (host MEDIASTATION, płyta F7BSI, model EliteMini Series). HEAD `ca1ebf8e96ae36fa751be299d160d2a5546faa1b`. Czas: 2026-11-28, 20:28-20:44 (czas lokalny). Aplikacja zbudowana z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0; log `start` ma `version` `1.0.0+ca1ebf8e...`.

| Scenariusz | Polecenie / działanie | Kto | Wynik | Dowód |
|---|---|---|---|---|
| verify: `npm run contracts`, `typecheck`, `npm test` | rekord z `## Implementation Notes` i `## Auto Run Result` (po łatkach przeglądu: 59 plików, 2333 testy, kod 0) | dev #1 | pass | Rekord nazywa polecenia, kod 0 i wynik, jest z ostatniej próby dev (HEAD bez zmian kodu od tamtej pory). Nie uruchamiano ponownie. |
| verify: ↓ po użyciu kontrolki stawia ring na niej (ten sam tytuł), inny tytuł: play/pauza | czytanie `watch-bar-memory.test.ts` | dev #1 | pass | 27 przypadków `it(...)` pokrywa każdy wiersz macierzy (bez pamięci, przycisk panelu, przycisk `player`, oś, `repeat`, brak kontrolki, `pending` z zastępstwem, ruch to nie użycie, `none`, inny tytuł, ten sam serial, wyjście z `watch`, nowy dokument z 0 `Storage.setItem`, model chwilowo brak, klucz `null`, 3 przypadki `onPause`, powrót po `onPause`). Każdy przypadek asercją sprawdza `ringUia`/liczbę ringów z opisu wiersza. |
| verify: `onPause` chowa pasek i panel | czytanie `watch-bar-memory.test.ts` (3 przypadki `onPause`) i `watch-panel.test.ts` l. 762 | dev #1 | pass | Asercja 0 ringów zaraz po `pause` i 0 ruchów wskaźnika; mutacje z AC 2 (bez `remember` 11 FAIL, bez `dropBar` 4 FAIL) w Implementation Notes. |
| AC 3: `check-watch-keys-prompt`, `check-dpad-verdict`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-netflix-pause.ps1 -SelfTest` | rekord dev | dev #1 | pass | Kod 0 w rekordzie (self-test pauzy: 280 przypadków; `run-all-check-selftests.ps1` 24 x 2 edycje, 0 nieudanych). |
| `dotnet test MediaStation.slnx` | rekord dev | dev #1 | pass | 5444 testów, 0 nieudanych, 1 pominięty. Merge checks Epic Leada puszczą zestaw ponownie. |
| AC 6: `git diff --stat 8b3f1a5` | czytanie | this stage | pass | 13 plików, 1276 wstawień, 51 usunięć; tylko pliki z Tasks i plan; `web/page/runtime/`, `src/`, `config\` poza listą (0 wpisów); `steps-14-watch-panel.ps1` 40 linii zmienionych, `check-netflix-pause.ps1` 133: bez pełnych przepisań (CRLF). |
| Live: `tools/check-netflix-dpad.ps1` (krok 14c z D4) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`, przebieg 1 | this stage | pass (czerwony tylko DW-369) | Kod 1, `VERDICT FAIL (1 problems)`: jedyny problem `[16] unexpected log warn: inputHookReregistered` = DW-369, znany czerwony, wyłączony nazwą. Brak `windowCommand`/`commandFailed`/`ForegroundDenied`. Krok 14 bez problemu (DW-156 nie wystąpił). Dowody: `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261128-192944\measurements.jsonl`: `watch-keys-j5-bar-back` (`handled` true, `rings` 0, `screens` 0, `dispatched` 0); `watch-keys-j5-memory` (`target` `ring`, `rings` 1, `ringUia` `control-audio-subtitle`); `watch-keys-memory-timeline` (`target` `ring`, `ringUia` `timeline`); `watch-keys-memory-back` (`handled` true, `rings` 0, `screens` 0, `dispatched` 0); `panelStopped` 0, `nextStopped` 0, `timelineStopped` 0 (liczniki w rekordach). |
| Live: `tools/check-netflix-pause.ps1` (krok 5b z D5) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` | this stage | pass | Kod 0, `VERDICT PASS` (zdanie werdyktu: Home z pokazanym paskiem zdjął pasek i ring, OK wznawia przez `video.play()` bez klawisza). Dowody: `...\netflix-pause-evidence-20261128-193643`, rekord `bar-home`: `ran` true, `ringBefore` `control-play-pause-pause`, `barShownBefore` true, `outcome` `paused`, 10 próbek po powrocie: `paused` true i `rings` 0 w każdej, `barShown` false w ostatnich 5, po OK `resumedPaused` false, `t` 8,80 do 9,36, `dispatched` 0. Czerwony krok 8e (DW-255) nie wystąpił. |
| Live: `tools/check-smoke.ps1` (`--smoke netflix`) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` | this stage | pass | Kod 0, `VERDICT PASS`, 2 przebiegi pass; dowody `...\smoke-evidence-20261128-194230`. Netflix pominął bramkę profilu w przebiegu 2 (dopuszczone przez kontrolę). |
| Zgłoszone przez dev: jednorazowe `[16] windowCommand/commandFailed` (`ShowShell` `ForegroundDenied`) w przebiegu 1 D-pada | przebieg D-pada tej weryfikacji | this stage | nie powtórzyło się | W przebiegu tego etapu nie ma ani `windowCommand`, ani `commandFailed`, ani `ForegroundDenied`. Jedna próbka z dev + jedna czysta tutaj: nie nazywam przyczyny; to jednorazowa odmowa pierwszego planu przez system, kandydat na wpis DW tylko jeśli wróci. |
| Poza liczoną zawartością: po przebiegu wybór dźwięku/napisów i prędkość na koncie | brak wyboru pozycji w kontrolach 14c/5b (D4: bez wyboru pozycji) | this stage | pass | Kontrole nie wybierają pozycji; `panelStopped` 0. |
| J5 z prawdziwym pilotem i wybór napisów | — | — | not-applicable | Zbiorczy odbiór na UM760 (verify wpisu, plan `## Verification`). |
| Tytuł inny, następny odcinek, przeładowanie, Alt+Tab, adopcja, wybudzenie | — | — | not-applicable | Działania na koncie poza granicami kontroli; pokrywa Vitest (plan `## Verification`). |

Zasady `workflow.requirements`: zmiana UI/input/hosta: uruchomiono proces aplikacji z HEAD (publish + żywe kontrole). Zrzuty ekranu dla kryteriów wizualnych: plan nie ma kryterium wizualnego poza rekordami JSONL ringu, więc zrzutów nie wymagano (kontrola `check-smoke` zapisała `watching-2.png` w katalogu dowodów).

Znane czerwone: DW-369 (wystąpiło, nazwane wyżej), DW-156 i DW-255 (nie wystąpiły).

Verification verdict: pass