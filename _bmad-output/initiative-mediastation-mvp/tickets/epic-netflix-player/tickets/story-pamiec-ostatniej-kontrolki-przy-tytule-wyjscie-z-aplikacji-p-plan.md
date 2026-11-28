---
title: 'Pamięć ostatniej kontrolki przy tytule, wyjście z aplikacji przy pasku (W8) i J5 przez pasek od początku do końca'
type: 'feature'
ticket: '9'
created: '2026-11-28'
status: ready-for-dev
baseline_revision: '8b3f1a5c3bce6d63772165ae92657e228b5a5559'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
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

## Plan Change Log

## Review Triage Log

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

Status: ready-for-dev

### Etap planu

Etap: plan (Plan 13.9), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: medium` jak we wpisie (badanie nie dało powodu do podniesienia: zmiana jest w jednym module paska i w `onPause`, bez kontraktu Core). Bramka READY FOR DEVELOPMENT: po jednej naprawie (kształt parametru zastępstwa w Code Map był zostawiony dev) przeszła. Decyzje (auto): D1 „użyta” kontrolka to klawisz z wynikiem `player` albo `panel`, także oś czasu; D2 klucz tytułu `seriesId ?? videoId` z `playbackInfo` (następny odcinek tego serialu zachowuje pamięć); D3 zastępstwo play/pauzą tylko dla ↓; D4 krok 14c dostaje (8b), (8c), (31), (32); D5 krok 5b kontroli pauzy (Home przy pasku); D6 DW-198 `done`; D7 po jednym żywym przebiegu D-pada i pauzy w dev według briefu; D8 znane czerwone kroki (DW-156, DW-369, DW-255). `followup_review_recommended` zostaje `false`: ustawia go tylko Finalize kroku 4 (krok dołączony skilla, decyzja użytkownika 2026-11-15). Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.9` bez folderu dał „no active initiative”; z folderem epiki (`find <epic folder> 9`) przeszedł.
