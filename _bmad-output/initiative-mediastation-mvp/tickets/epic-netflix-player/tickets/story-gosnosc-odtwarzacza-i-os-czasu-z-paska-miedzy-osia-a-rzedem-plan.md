---
title: 'Głośność odtwarzacza i oś czasu z paska: ↑/↓ między osią a rzędem, ←/→ na osi przewijają, suwak głośności zmienia tylko odtwarzacz'
type: 'feature'
ticket: '8'
created: '2026-11-28'
status: built
baseline_revision: '46b9670b0089da2242c42db71310d394058e8092'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred: []
blocked_at: "2026-11-28"
blocked_reason: "live smoke check (tools/check-smoke.ps1) was declined by the user; review done, finalize and commit not done"
---

<intent-contract>

## Intent

**Problem:** Po 13.7 ↑ w rzędzie paska nic nie robi, więc oś czasu nie ma ringu, a OK na głośności daje `none`. CAP-8 na `watch` wymaga, żeby pilot doszedł do osi czasu i do suwaka głośności (W1, W3, W10, W11).

**Approach:** Pasek dostaje drugi poziom: ↑ z rzędu stawia ring na osi czasu (`timeline`), ↓ wraca na kontrolkę rzędu, na której ring był ostatnio. Na osi ←/→ to zaufane `ArrowLeft`/`ArrowRight`, jak przy oglądaniu, także przy `repeat`. Kontroler paneli dostaje czwarty rodzaj, `volume`: OK otwiera go najechaniem, ring `inset` stoi na `scrubber`, a ↑/↓ naciskają suwak w punkcie dla wartości obecnej ±10 %. Krok 14c kontroli D-pada dostaje część głośności i część osi czasu.

## Boundaries & Constraints

**Always:**
- Łańcuch W6 bez zmian: `soleTargets`, nakładka, panel, pasek z ringiem, przycisk pominięcia, oglądanie (AD-6 „Pierwszeństwo (W6)”).
- Oś czasu (AD-6 „Oś czasu”, W11): ←/→ to tylko `trustedKey('ArrowLeft')` i `trustedKey('ArrowRight')`, jeden klawisz na akcję, także na każdą akcję z `repeat: true`; OK na osi jak przy oglądaniu (`video.play()` przy pauzie, inaczej `Space`). Ring na osi to ring zewnętrzny na całym `[data-uia="timeline"]` przez `withoutScroll` (W9).
- Głośność (AD-6 „OK na kontrolce”, „Suwak”, W3): otwarcie sekwencją najechania (`HOVER_EVENTS`) na `control-volume-*`, bez `click()`; zamknięcie zdarzeniami opuszczenia na korzeniu i na przycisku, jak każdy panel. Krok to naciśnięcie na `scrubber` w punkcie z geometrii `scrubber-rail` (D3). Wartość obecna to `video.volume` przy każdym klawiszu, bez kopii w driverze.
- `actionResult` z listy AD-7: ↑ na oś i ↓ do rzędu `ring`; ↑ na osi, ↓ w rzędzie, ↑/↓ z `repeat`, ←/→ i OK na suwaku, krok na granicy 0 albo 100 % `none`; ←/→ i OK na osi `player`; OK na głośności i krok suwaka `panel`.
- Zaufane klawisze dalej tylko `Space`, `ArrowLeft`, `ArrowRight` (AD-1). Bez niezaufanych zdarzeń klawiatury.
- Zachowaj CRLF w plikach z CRLF. Commity po ścieżkach, po angielsku; kod i komentarze po angielsku.
- Żywe przebiegi w granicach konta epiki (Notes 2026-11-27): kafelek kontroli albo kopia profilu, tytuł tylko z `progress-card`, pauza i powrót pozycji na końcu. Głośność, wyciszenie i prędkość po kroku mają wartości sprzed kroku.

**Never:**
- Bez wskaźnika na `timeline`, `timeline-bar` i `timeline-knob`; bez przeciągania suwaka (AD-6, DW-366).
- Bez `click()` na `control-volume-*` (przełącza wyciszenie); bez zaufanego `ArrowUp`/`ArrowDown`; bez zmiany głośności TV, AudioRouter i wyciszenia w tle (AD-5).
- Poza paskiem i panelem ↑/↓ nie zmieniają głośności (W2): gałąź oglądania bez zmian.
- Na żywo: bez kliku `control-next`, bez żadnego zdarzenia na pozycjach paneli odcinków, prędkości oraz dźwięku i napisów.
- Bez pamięci ostatniej kontrolki przy tytule i bez zmian `onPause` poza zamknięciem panelu głośności (13.9).
- Bez nowej wartości `PageActionTarget`, zmiany kontraktu Core, metody CDP. Nie zmieniaj `runtime/focus.ts`, `PROMPTS`, `OVERLAY_MAIN`.
- Nie dotykaj `config\` użytkownika, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów, release'ów. Nie ustawiaj `hitl`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| ↑ z rzędu | ring na dowolnym przycisku rzędu, oś widoczna | ring zewnętrzny na `timeline`, `ring`, ruch paska, licznik od nowa | oś niewidoczna → `none`, ring zostaje |
| ↑ na osi; ↓ w rzędzie | ring na osi albo w rzędzie | `none`, ring bez zmiany, licznik od nowa | — |
| ↓ z osi | ring na osi, wcześniej na `control-speed` | ring na `control-speed`, `ring` | ten przycisk niewidoczny → play/pauza, bez niej pierwszy przycisk rzędu; pusty rząd → `none` |
| ←/→ na osi | ring na osi | 1 × `trustedKey('ArrowLeft'/'ArrowRight')`, `player`, ring zostaje, 0 zdarzeń wskaźnika na osi | — |
| `repeat` na osi | 3 akcje → z `repeat: true` co 500 ms | 3 × `ArrowRight`, każda `player`; ring jest 5 s po ostatniej | — |
| ↑/↓ z `repeat` | rząd albo oś | `none`, ring bez ruchu | — |
| OK na osi | pauza / gra | `video.play()` bez klawisza / `trustedKey('Space')`; `player`, ring na osi | odrzucone `play()` → `Space` (jak przy oglądaniu) |
| Back na osi | ring na osi | pasek schowany bez ringu, `handled: true`, bez `history.back` | — |
| Oś przerysowana | `timeline` wypada z DOM | ring na nowym `timeline` w tym samym tiku | brak osi → ring znika (W7) |
| OK na głośności | ring na `control-volume-high`, `watch-volume.html` | 6 zdarzeń najechania na przycisku, 0 `click()`, `muted` bez zmiany, `panel`; ring `inset` na `scrubber` | panel nie przychodzi w 2 s → ring na przycisku, następne OK otwiera znowu |
| ↑/↓ na suwaku | `video.volume` 0,5 | naciśnięcie (najechanie, `down` z `buttons: 1`, `up`, `click`) w punkcie dla 0,6 / 0,4; `panel`; ring zostaje | brak `video` albo `scrubber` → `none` |
| Granica | `volume` 1 i ↑; 0 i ↓; 0,96 i ↑ | `none` bez zdarzeń; `none` bez zdarzeń; naciśnięcie w punkcie dla 1,0 i `panel` | — |
| `repeat` na suwaku | ↑ z `repeat: true` | krok jak przy `press` | — |
| ←/→ i OK na suwaku | panel głośności | `none`, 0 zdarzeń, wartość bez zmiany | — |
| Back w panelu głośności | panel z ringiem | opuszczenie na korzeniu i na `control-volume-*`, ring na przycisku głośności (także po zmianie `data-uia` na `-low`), `handled: true` | przycisk niewidoczny → ring w pierwszym tiku z przyciskiem |
| Netflix zamyka panel (W7), nakładka (W6), `onPause` (W8) | panel głośności | jak przy innych panelach (13.7) | — |
| W11 przy panelu głośności | 10 s bez klawisza | ruch na `player` co ≤ 1 s, panel i ring zostają | — |
| Poza paskiem (W2) | oglądanie, bez ringu | ↑ `none` bez klawisza; ↓ pokazuje pasek; 0 zmian `volume` | — |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; polecenie z AGENTS.md). Pliki `web/` i `tools/` mają CRLF.

Fakty z pomiaru 13.1 (`## Wynik pomiaru` planu 13.1) i z surowego zrzutu `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-20261127-231123\panel-volume.html` (sprawdzone 2026-11-28, tylko struktura):
- Panel głośności: korzeń `watch-video-volume-content` jest w DOM tylko przy otwartym panelu (brak w `bar-shown.html` i w zrzutach innych paneli). W środku tylko `div`: `scrubber` (`role="slider"`, `aria-valuenow`, pionowy, `padding: 1.35rem 1.125rem`) > `scrubber-rail` (`height: 100%` treści) > `scrubber-rail-filled`, `scrubber-knob`. Bez `button`, więc W6 nie widzi nakładki.
- Naciśnięcie na `scrubber` w 25 % i 75 % jego wysokości dało 0,207 i 0,796. To pasuje do szyny o wysokości treści (ok. 150 z 176 px, margines ok. 13 px): wartość = (dół szyny − y) / wysokość szyny. Zdarzenia szły na `scrubber`; naciśnięcie zdjęło wyciszenie (`muted` true → false).
- `click()` na `control-volume-*` przełącza wyciszenie; najechanie otwiera panel bez zmiany głośności. Po zmianie wartości przycisk zmienia `data-uia` (`-high`, `-low`, `-off`).
- `timeline` > `timeline-bar` > `timeline-knob` (`role="slider"`) są w `watch-bar.html`; `[data-uia="timeline"]` jest już w `CHROME`.

Driver Netflixa:
- `web/page/drivers/netflix/watch-dom.ts` -- dodaj `VOLUME_PANEL = '[data-uia="watch-video-volume-content"]'` do `PANELS` l. 21 (więc i do `CHROME`); komentarz l. 16–17. Wyodrębnij z `dispatchMouse` l. 61 zdarzenia w podanym punkcie (`clientX`, `clientY`) i dodaj `pressPointerAt(element, point)`; `pressPointer` l. 80 woła ją ze środkiem elementu, bez zmiany kolejności zdarzeń.
- `web/page/drivers/netflix/watch-panel-kinds.ts` -- `PanelKind` z `volume`; wpis `volume: { root: VOLUME_PANEL, button: '[data-uia^="control-volume-"]', open: 'hover' }`; `panelItems('volume')` = `[data-uia="scrubber"]` w korzeniu; `startItem` dla `volume` = `scrubber`; `neighbour` nie zna `volume` (typ `Exclude<PanelKind, 'audio-subtitle' | 'volume'>`); `scrollContainer('volume')` = `null`.
- Nowy `web/page/drivers/netflix/watch-volume.ts` (CRLF, liść: import tylko z `watch-dom.ts`) -- `volumeStep(document, root, key: 'up' | 'down'): ActionTarget` według D3.
- `web/page/drivers/netflix/watch-panel-controller.ts` -- `panelKey` l. 262: dla `volume` ↑/↓ → `volumeStep`, ←/→ i OK → `none` (ring wraca na `scrubber`, gdy wypadł). Nagłówek l. 1–3: cztery rodzaje. Reszta (otwarcie, `failedClose`, `syncPanel`, `closeOpenPanels`) obsługuje głośność przez tabelę rodzajów.
- `web/page/drivers/netflix/watch-bar-controller.ts` -- stan ringu `{ element, slot: BarSlot | 'timeline' }` i nowe pole `rowSlot: BarSlot` (miejsce rzędu przed ↑, domyślnie `play-pause`). `barAction` l. 134: nowy parametr `player: (key: 'ok' | 'left' | 'right') => ActionTarget`; ↑/↓, ←/→, OK na osi według macierzy; `repeat` przy ↑/↓ `none`; OK na `volume` → `openPanelFromBar(..., 'volume')` (l. 166 z czterema rodzajami, komentarz l. 160–161). `liveRing` l. 87: oś przerysowana → nowy `timeline` w `WATCH_VIEW`. Nowa funkcja `timelineShown(document, focus)` (`shownOnWatch` na `timeline`). `resetBar` czyści `rowSlot`.
- `web/page/drivers/netflix/driver.ts` -- wyodrębnij z `onAction` l. 588–600 funkcję klawiszy odtwarzacza dla `ok`, `left`, `right` (`video.play()` albo `Space`, `ArrowLeft`, `ArrowRight`) i przekaż ją do `barAction` l. 579; gałąź oglądania woła tę samą funkcję, bez zmiany zachowania. Nagłówek pliku: oś czasu i głośność.

Testy Vitest (CRLF; wzór `watch-panels.test.ts`: cały runtime, `deliver`, tik, fałszywy zegar, makieta Netflixa, `layout`):
- Nowy `web/page/drivers/netflix/watch-volume.test.ts` na `watch-bar.html` i `watch-volume.html`: makieta rysuje korzeń głośności z szablonu fixture'a 1,5 s po najechaniu na `control-volume-*`, usuwa go 1,2 s po opuszczeniu; `pointerdown` na `scrubber` ustawia `video.volume` z `clientY` i prostokąta `scrubber-rail` (np. top 600, height 150), `muted = false`, i zmienia `data-uia` przycisku (`-high` > 0,5, `-low` > 0, `-off`). Wiersze macierzy o głośności i W2; kolejność, `isTrusted: false` i `buttons` zdarzeń; 0 `click()` na przycisku; 0 `trustedKey`.
- Nowy `web/page/drivers/netflix/watch-timeline.test.ts` na `watch-bar.html` (prostokąt osi w `layout`): wiersze macierzy o osi; nasłuch na `timeline` liczy `pointerdown`, `mousedown`, `click` (0); `trustedKey` tylko z AD-1.
- `watch-bar.test.ts` l. 389 (↑ i ↓ w rzędzie nic nie robią): zostaje ↓; ↑ przechodzi do `watch-timeline.test.ts`. L. 487–488 (OK na głośności `none`): usuń, przypadek jest w `watch-volume.test.ts`. L. 793 (bez ringu ↑ nic) bez zmian.
- `check-watch-panel.test.ts` i `check-watch-prompt.test.ts` -- nowe pola sondy i blokady strażnika z D4.

Kontrola D-pada (krok 14c, D4):
- Nowy `tools/check-netflix-dpad/steps-14-watch-levels.ps1` (CRLF, strażnik dot-source jak l. 8 `steps-14-watch-panel.ps1`) -- `Test-WatchVolume`, `Test-WatchTimeline`. Wpis w `$dpadFiles` `tools/check-netflix-dpad.ps1` l. 420 za `steps-14-watch-panel.ps1`, dot-source przed l. 505, lista plików l. 52–53.
- `tools/check-netflix-dpad/steps-14-watch-panel.ps1` l. 387–389 -- po `Test-WatchSidePanel` wywołaj `Test-WatchVolume`, potem `Test-WatchTimeline`, potem (9). Użyj `Move-WatchBarTo` l. 54, `Send-WatchBack` l. 27, `Get-GuardCounts` l. 20; `Press-WatchKeyDom` i `Restore-WatchPosition` z `steps-14-watch-keys.ps1` l. 126, 147.
- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchProbeTemplate` l. 286–329: `ringUia` także dla `timeline` (l. 299), `kindOf` i `panelKind` z `volume` (l. 307, 318), `panelRing` dla głośności `{ kind: 'volume', uia }`, nowe pola `volume` i `muted`. `PANELS` l. 342 z korzeniem głośności. Strażnik l. 383–440 według D4. Limit 600 linii na plik (`tools/check-dpad-verdict.ps1`).
- `tools/check-watch-keys-prompt.ps1` -- symulowany odtwarzacz: panel głośności i oś czasu, przypadki zatrzymań nowych części.

Dokumenty (stan kodu i wynik pomiaru, reguły bez zmian):
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- l. 219 stan kodu po 13.8; l. 228 zdanie „Dla panelu głośności sprawdzi to żywa kontrola wpisu 13.8 …”: wynik `panelHeld` głośności z katalogiem dowodów; l. 231 („Suwak”): punkt z szyny `scrubber-rail`.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- l. 200 „Stan drivera”: stan po 13.8.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-366 l. 3863–3870: `Update 2026-11-28 (auto), Dev 13.8` z powodem (AD-6 naciska w punkcie, bez przeciągania; driver tego nie potrzebuje) i `status: done 2026-11-28`; DW-198: `Update` stanu.
- Świeży worktree: `web/node_modules` nie istnieje, więc najpierw `npm ci` w `web/`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/watch-dom.ts` -- `VOLUME_PANEL` w `PANELS`, `pressPointerAt` -- W6, AD-6 „Suwak”.
- [ ] `web/page/drivers/netflix/watch-panel-kinds.ts`, `web/page/drivers/netflix/watch-volume.ts`, `web/page/drivers/netflix/watch-panel-controller.ts` -- rodzaj `volume` i krok suwaka według D3 -- W3, W5–W9.
- [ ] `web/page/drivers/netflix/watch-bar-controller.ts`, `web/page/drivers/netflix/driver.ts` -- oś czasu według D1, D2; OK na głośności -- W1, W10, W11.
- [ ] `web/page/drivers/netflix/watch-volume.test.ts`, `watch-timeline.test.ts`, `watch-bar.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts` -- przypadki każdego wiersza macierzy z fałszywym zegarem i makietą -- dowód na fixture'ach.
- [ ] `tools/check-netflix-dpad/steps-14-watch-levels.ps1`, `tools/check-netflix-dpad/steps-14-watch-panel.ps1`, `tools/check-netflix-dpad/page-expressions.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-watch-keys-prompt.ps1` -- krok 14c według D4 i self-test -- verify wpisu.
- [ ] Żywy przebieg w etapie dev (raz, nowe części kroku 14c, lekcja epiki w briefie): po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`; w Implementation Notes maszyna, kod wyjścia, katalog dowodów, `panelHeld` głośności, kroki osi, czerwone kroki z D5. `panelHeld` false → D6.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- stan kodu, wynik pomiaru, DW-366 i DW-198 według Code Map -- opis zgodny z kodem.

**Acceptance Criteria:**
- Given gałąź po zmianach, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then każde kończy się kodem 0, a wypis Vitest ma przypadki każdego wiersza macierzy w `watch-volume.test.ts` i `watch-timeline.test.ts`.
- Given chwilowe usunięcie gałęzi `volume` z `panelKey` albo gałęzi osi z `barAction`, when `npm test`, then przypadki kroku suwaka albo przewijania na osi dają FAIL; po cofnięciu PASS.
- Given gałąź po zmianach, when biegną `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, then każdy kończy się kodem 0.
- Given aplikacja z gałęzi na bieżącej maszynie, when biegnie `tools/check-netflix-dpad.ps1`, then kod 0 albo tylko czerwony krok z D5, a dowody kroku 14c mają rekordy z D4: `watch-keys-volume-open` (ring `inset` na `scrubber`, `muted` i `volume` jak przed), `-volume-hold` z `panelHeld` true, `-volume-step` (zmiana o 0,1 ± 0,03 i powrót), `-volume-back` (ring na `control-volume-*`, `volume` i `muted` jak przed krokiem), `watch-keys-timeline-up`, `-timeline-seek` (`trustedKeyDispatched` `ArrowRight`, potem `ArrowLeft`, `t` przesunięte i z powrotem), `-timeline-down`; `volumeStopped`, `timelineStopped`, `panelStopped` i `nextStopped` 0.
- Given aplikacja z gałęzi, when biegną `tools/check-netflix-pause.ps1` i `tools/check-smoke.ps1`, then każdy kończy się kodem 0 albo tylko czerwonym krokiem z D5.
- Given `git diff --stat 46b9670b0089da2242c42db71310d394058e8092`, when czytasz liczby linii, then każdy plik pokazuje tylko zmienione linie (CRLF), a `runtime/focus.ts`, `src/` i `config\` nie są na liście.

## Implementation Notes

2026-11-28, Dev 13.8, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Decyzje i niespodzianki:
- `dispatchMouse` dzieli się na obliczenie środka i `dispatchMouseAt` (punkt `clientX`/`clientY`); `pressPointerAt` bierze punkt bez zaokrąglenia. Żywy krok ↓ z 1,0 dał 0,903, więc ułamkowy `clientY` działa na Netfliksie.
- `volumeStep` bierze `video` z `WATCH_VIEW`, a `playerAction` (`driver.ts`) z `document`: oba widzą ten sam jedyny `<video>` odtwarzacza.
- Stan paska: `Ring.slot` to `BarSlot | 'timeline'`, a `rowSlot` zapamiętuje przycisk rzędu przy ↑; `clearState` i `resetBar` go czyszczą. ↑/↓ z `repeat` dają `none` (D1).
- Krok 14c: nowy plik `steps-14-watch-levels.ps1` (limit 600 linii na plik zachowany: `page-expressions.ps1` ma 580). Przywrócenie głośności konta idzie przez API odtwarzacza (`setVolume`, `setMuted`), też w `finally` przy wyjątku.
- Symulacja `check-watch-keys-prompt.ps1`: `[math]::Min/Max` z liczbami całkowitymi obcinało wartość do 0, więc w symulacji są literały `1.0` i `0.0`.
- Pliki `.ts` i `.ps1` miały CRLF w drzewie roboczym (indeks Gita ma LF); na czas edycji zamieniałem je na LF i przywróciłem CRLF po przeglądzie. `deferred-work.md` ma mieszane końce linii, więc edytowałem go bez normalizacji.
- Znany czerwony objaw z kroku 6 (nie z 14c): `inputHookReregistered` (`silentHold`) w dwóch z trzech przebiegów D-pada; wcześniej bywał też o 08:20 i 12:39.

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 32 zgłoszonych pozycji (blind-hunter 14, edge-case-hunter 9, verification-gap 2 uwagi, intent-alignment 7 punktów rozbieżności), zgrupowane w wierszach niżej: medium 1, low 5 naprawionych i 3 odrzucone, reszta false; high 0, maybe-false 0
- findings:
  - `[medium]` `[patch]` brak przywrócenia głośności konta, gdy klawisz lub odczyt rzuci wyjątek między dwoma krokami suwaka — `try/finally` z `Set-WatchVolume` w `Test-WatchVolume` (naprawione, sim `volume-restored` przechodzi).
  - `[low]` `[patch]` nieudane przywrócenie (`failed`) nie dawało `Problem` — dodany `Problem` w kroku (24) (naprawione).
  - `[low]` `[patch]` nagłówek EXPERIENCE „Stan drivera (wpis 13.7)” nie nazywał 13.8 — poprawiony.
  - `[low]` `[patch]` opis kroku 14 w `steps-14-watch-keys.ps1` nie obejmował (20)–(30) — dodany.
  - `[low]` `[patch]` test W6 miał asercję `not.toBe('player')` — zamieniona na `toBe('none')`.
  - `[low]` `[patch]` nazwa testu „do nothing the first time” nie zgadzała się z treścią — zmieniona.
  - `[low]` `[reject]` `repeat` na suwaku wysyła krok przy każdym powtórzeniu — zgodne z opisem wpisu („`repeat` powtarza”) i wierszem macierzy; nie wada.
  - `[low]` `[reject]` OK z `repeat` na osi przełącza pauzę — plan: „OK na osi jak przy oglądaniu”, a gałąź oglądania ma to samo zachowanie; nie zmieniam.
  - `[false]` `[reject]` tolerancja 0,03 kroku suwaka zbyt ciasna wobec pomiaru 13.1 — pomiar dotyczy `scrubber` z marginesem, żywy krok ↓ z 1,0 dał 0,903 (błąd 0,003).
  - `[false]` `[reject]` ułamkowe `clientY` psuje wartość — żywy przebieg 0,903 przy celu 0,9.
  - `[low]` `[reject]` zerowa wysokość szyny, dwa klawisze przed odświeżeniem `video.volume` — nieosiągalne w praktyce, naprawa dodaje strażnik; odrzucone.
  - `[low]` `[reject]` duplikaty harnessu w nowych testach, styl długich akapitów w architekturze, magiczne indeksy w symulacji — kosmetyka.
  - `[false]` `[reject]` pozostałe uwagi blind-hunter (raportowanie skumulowanych liczników strażnika dwa razy, `${WATCH_VIEW} video` kontra `document`, zaokrąglenie, niejasność live OK na osi) — nie dają złego wyniku w kodzie; OK na osi nie jest naciskane na żywo celowo (zmieniłoby pauzę konta), Vitest je pokrywa.
  - `[false]` `[reject]` uwagi intent-alignment (±10 s po stronie Netfliksa, brak odczytu głośności TV, pauza i smoke bez kodu w diffie) — opisowe; skutków nie ma. Smoke nie biegł (decyzja użytkownika), co jest warunkiem `blocked`.

## Design Notes

**D1. Oś czasu (2026-11-28 (auto), Plan 13.8).** Pasek ma dwa poziomy (W1). Driver zapamiętuje `rowSlot` przy ↑ i wraca na niego przy ↓; gdy ten przycisk zniknął, na play/pauzę, potem na pierwszy przycisk rzędu. `repeat` przy ↑/↓ daje `none`, bo ring nie ma przebiec między poziomami (W11 mówi o powtórzeniu tylko na osi i na suwaku). Każda akcja na osi, także `repeat`, liczy czas chowania od nowa; ruch paska idzie jak dziś (bez ruchu przy `repeat`).

**D2. Jedna droga klawiszy odtwarzacza (2026-11-28 (auto)).** ←/→ i OK na osi idą tą samą funkcją co przy oglądaniu, wyodrębnioną z `onAction` i podaną do `barAction` parametrem. Moduł paska dalej nie importuje `driver.ts`, a oś i oglądanie nie mogą się rozjechać (AD-6: „jak przy oglądaniu”).

**D3. Krok suwaka (2026-11-28 (auto)).** `volumeStep`: `v` = `video.volume` z `WATCH_VIEW`; cel `t` = `v ± 0,1` przycięty do 0–1; `|t − v| < 0,005` → `none` bez zdarzeń. Punkt: `x` środek `scrubber-rail`, `y = rail.bottom − t × rail.height`, przycięty do szyny; bez szyny prostokąt `scrubber`. Zdarzenia na `scrubber` przez `pressPointerAt`: najechanie, `pointerdown`/`mousedown` z `buttons: 1`, `pointerup`/`mouseup`, `click`. Najechanie przed naciśnięciem to sekwencja z pomiaru 13.1 (bez ruchu między `down` a `up`, więc bez przeciągania). Wyciszony odtwarzacz: krok liczy od `video.volume`, a naciśnięcie zdejmuje wyciszenie jak w Netflixie; pilot nie wycisza (W3).

**D4. Krok 14c: głośność i oś czasu (żywa kontrola).** Po (19) (ring na `control-episodes`, przy filmie na `control-speed`): (20) ← najwyżej 4 razy, aż ring na `control-volume-*` (nazwa z `controls` w `$WatchDomExpression`; każdy klawisz zmienia `ringUia`); (21) OK: w 5 s `panelKind` `volume`, 1 ring `inset` na `scrubber`, 0 zewnętrznych, `[panel]`, `volume` i `muted` jak przed, 0 zaufanych klawiszy; (22) 3 s bez klawisza → `panelHeld`; (23) ←, → i OK: każde `[none]`, wartość i ring bez zmian; (24) ↓ (przy `volume` < 0,1 najpierw ↑) i klawisz przeciwny: `[panel]` dwa razy, wartość o 0,1 ± 0,03 w tę stronę i z powrotem ± 0,03; przy różnicy > 0,001 od wartości przed krokiem kontrola ustawia ją dokładnie (`setVolume` API odtwarzacza, a bez niego `video.volume`, jak `apply` w `tools/netflix-watch-bar-probe.mjs`) i zapisuje `volumeRestored`; (25) Back: w 3 s panel zamknięty, ring na `control-volume-*`, `handled: true`, 0 `pageScreen`, `volume` i `muted` jak przed; (26) ↑: `ringUia` `timeline`, `[ring]`, 0 zaufanych; (27) ↑: `[none]`; (28) → (`-Trusted 'ArrowRight'`): `[player]`, `t` większe o 5–25 s, ring na osi, pauza trwa; (29) ← (`-Trusted 'ArrowLeft'`): `[player]`, potem `Restore-WatchPosition` do `t` sprzed (28); (30) ↓: ring na `control-volume-*`, `[ring]`. Potem (9) jak dziś. Strażnik: zatrzymuje i liczy `click` na `control-volume-*` (`volumeStopped`) oraz `pointerdown`, `mousedown`, `click` w `timeline` (`timelineStopped`). Każdy błąd przed OK albo Back zatrzymuje krok znacznikiem `watch-panel:`. Rekordy: `watch-keys-volume-open`, `-volume-hold`, `-volume-keys`, `-volume-step`, `-volume-back`, `watch-keys-timeline-up`, `-timeline-seek`, `-timeline-down`; tylko `data-uia`, liczby i wartości logiczne.

**D5. Znane czerwone kroki bramek (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, wyłącznie `watch-keys-paused-left` (DW-156); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255), a pierwszy przebieg z czerwonym 8e powtórz raz. Krok 14 nie idzie do `$ExcludedSteps`; każdy inny problem kroku 14 to `fail`. Ekran `limit` daje „nie dotyczy” z powodem.

**D6. Panel głośności nie stoi przy ruchu paska.** AD-6 („OK na kontrolce”) wyklucza zapas `click()` dla głośności, bo przełącza wyciszenie. Gdy żywy krok da `panelHeld` false: etap dev kończy się `blocked` z pytaniem do architektury (zmiana sposobu trzymania to poprawka AD-6, nie decyzja wpisu).

**D7. Żywy przebieg w dev (2026-11-28 (auto)).** Brief i lekcja epiki każą uruchomić nowe części kontroli na żywo raz już w dev, a dodany krok skilla zostawia żywe kontrole etapowi weryfikacji. Plan bierze brief (jak 13.5–13.7): jeden przebieg `tools/check-netflix-dpad.ps1` w dev; pełny zestaw w etapie weryfikacji.

## Verification

**Commands:**
- `npm ci` w `web/` (świeży worktree) -- expected: kod 0.
- `npm run contracts`, potem `npm run typecheck`, potem `npm test` w `web/` -- expected: każde kod 0.
- `dotnet test MediaStation.slnx` w katalogu repo -- expected: kod 0 (kontrakt Core bez zmian; bramka merge'a; znany flake DW-348 `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` tylko po porównaniu z `master`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, to samo dla `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: każdy kod 0.
- `tools/run-all-check-selftests.ps1` w 5.1 i w `pwsh -NoProfile -File` -- expected: kod 0.
- `git diff --stat 46b9670b0089da2242c42db71310d394058e8092` -- expected: tylko pliki z Tasks i ten plan, bez pełnych przepisań (CRLF).

**Live (fp-verification stage):**
- Na bieżącej maszynie po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (krok 14c z D4), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (`--smoke netflix` na kopii profilu). Oczekiwane: kod 0 albo tylko czerwony krok z D5; `VERDICT`, katalog dowodów, `panelHeld` głośności i rekordy osi w planie.
- `repeat` na osi i na suwaku, granice 0 i 100 % oraz prawdziwy pilot: na żywo nie dotyczy (kontrola wysyła pojedyncze klawisze, a granica wymaga zmiany głośności konta o więcej niż krok); sprawdza je Vitest, a pilot idzie do zbiorczego odbioru na UM760.

## Auto Run Result

Status: built

### Etap planu

Etap: plan (Plan 13.8), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: high` jak we wpisie (dwa poziomy paska, zaufane klawisze z paska, czwarty rodzaj panelu, nowe części kroku 14c żywej kontroli). Bramka READY FOR DEVELOPMENT: po jednej naprawie (wynik przypadku 0,96 w wierszu „Granica”) przeszła. Decyzje (auto): D1 oś czasu z pamięcią miejsca rzędu i `repeat` przy ↑/↓ jako `none`, D2 jedna funkcja klawiszy odtwarzacza dla osi i oglądania, D3 krok suwaka z geometrii `scrubber-rail` (surowy zrzut 13.1: 25 % i 75 % wysokości `scrubber` dały 0,207 i 0,796, co pasuje do szyny z marginesem ok. 13 px), D4 krok 14c z głośnością i osią czasu w nowym pliku kroku, D5 znane czerwone kroki (DW-156, DW-255), D6 `blocked` do architektury, gdy panel głośności nie stoi przy ruchu paska, D7 jeden żywy przebieg kontroli D-pada w dev według briefu. DW-366 dostaje `Update` i `status: done` (Done when 9). `followup_review_recommended` zostaje `false`: ustawia go tylko Finalize kroku 4 (krok dołączony skilla, decyzja użytkownika 2026-11-15), choć brief prosił o ustawienie według ryzyka. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.8` bez folderu dał „no active initiative”; z folderem epiki przeszedł.

### Etap dev (Dev 13.8), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)

Status: built (Ticket lead dokończył Finalize, 2026-11-28 (auto)). Pierwotnie blocked: Warunek: uruchomienie `tools/check-smoke.ps1` (`--smoke netflix`) odrzucił użytkownik, więc etap stanął przed „Finalize”: brak wpisów Implementation Notes i Review Triage Log, brak commitu, brak statusu `built`. Przegląd diffu (`thorough`, 4 soczewki) odbył się; zmiany są w drzewie roboczym, niezacommitowane (baseline `46b9670b0089da2242c42db71310d394058e8092`, HEAD `8065855`).

Zrobione i sprawdzone:
- Kod: `watch-dom.ts` (`VOLUME_PANEL`, `pressPointerAt`), `watch-panel-kinds.ts` (rodzaj `volume`), `watch-volume.ts` (`volumeStep`), `watch-panel-controller.ts`, `watch-bar-controller.ts` (druga warstwa paska, `rowSlot`, `PlayerKey`), `driver.ts` (`playerAction`).
- Testy: nowe `watch-volume.test.ts`, `watch-timeline.test.ts`; zmienione `watch-bar.test.ts`, `watch-panels.test.ts`, `check-watch-panel.test.ts`, `check-watch-prompt.test.ts`. Mutacje gałęzi `volume` i osi dają FAIL, po cofnięciu PASS.
- Narzędzia: `steps-14-watch-levels.ps1` (krok 14c, (20)–(30)), `page-expressions.ps1`, `steps-14-watch-panel.ps1`, `steps-14-watch-keys.ps1` (opis), `check-netflix-dpad.ps1`, `check-watch-keys-prompt.ps1` (symulacja i 10 nowych przypadków).
- Dokumenty: architektura (AD-6: stan kodu i wynik pomiaru `panelHeld`), EXPERIENCE (stan drivera), DW-366 `done` z `Update`, DW-198 `Update`.

Polecenia (kod wyjścia; drzewo robocze na HEAD `8065855`, bez commitu):
- `npm run contracts`, `npm run typecheck`, `npm test` w `web/`: 0, 0, 0 (58 plików, 2306 testów). Po poprawkach z przeglądu powtórzono tylko `watch-timeline.test.ts` (20 przypadków) i samotesty narzędzi.
- `tools/run-all-check-selftests.ps1`: 0 w 5.1 i w pwsh 7 (24 kontrole × 2 edycje); `check-watch-keys-prompt.ps1`, `check-dpad-verdict.ps1`: 0 po poprawkach.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`: 0. `dotnet test MediaStation.slnx`: nie uruchomiono (C# bez zmian).

Na żywo:
- `tools/check-netflix-dpad.ps1`: przebieg 1 (`netflix-dpad-evidence-20261128-165013`) i 2 (`-165648`) `VERDICT FAIL` z jedynym problemem `[16] unexpected log warn: inputHookReregistered` (`silentHold` z kroku 6, poza 14c; znany, był o 08:20 i 12:39 przed zmianami 13.7 i w przebiegu 3 wpisu 13.7). Przebieg 3 (`-170339`): `VERDICT PASS`. Krok 14c zielony we wszystkich trzech: `watch-keys-volume-open` (ring `inset` na `scrubber`, `volume` i `muted` jak przed), `-volume-hold` (`panelHeld` true), `-volume-keys` (`none` ×3), `-volume-step` (↓ 1 → 0,903, ↑ z powrotem 1, `volumeRestored` null), `-volume-back` (ring na przycisku głośności), `watch-keys-timeline-up`, `-timeline-seek` (`ArrowRight` t 0 → 9,093, `ArrowLeft` z powrotem), `-timeline-down`; `volumeStopped`, `timelineStopped`, `panelStopped`, `nextStopped` 0.
- `tools/check-netflix-pause.ps1`: `VERDICT PASS` (`netflix-pause-evidence-20261128-170959`).
- `tools/check-smoke.ps1` (`--smoke netflix`): nie uruchomiono (odrzucone przez użytkownika).

Przegląd (`thorough`, `lenses_ran`: blind-hunter, edge-case-hunter, verification-gap, intent-alignment): bez luk wobec intencji. Poprawione (patch): przywrócenie głośności konta w `finally` przy wyjątku między klawiszami, `Problem` przy nieudanym przywróceniu, nagłówek EXPERIENCE „wpisy 13.7 i 13.8”, opis kroków (20)–(30) w nagłówku kroku 14, asercja testu W6 (`none`), nazwa testu. Odrzucone jako nieszkodliwe lub niskie: `repeat` na suwaku (zgodne z intencją i macierzą), OK z `repeat` na osi (jak przy oglądaniu), tolerancja 0,03 (żywy ↓ dał 0,903), zdublowany kod harnessu testów, styl długich akapitów w dokumentach.

Residual: `followup_review_recommended` zostaje `false` (nic nie zatwierdzono na poziomie `high`; ryzyko nieznane to tylko brak smoke i `dotnet test`).

Smoke `--smoke netflix`: pominięty w dev (decyzja Ticket leada 2026-11-28 (auto), odmowa uprawnienia w sesji dev); uruchamia go etap weryfikacji. `dotnet test MediaStation.slnx`: 0 (5443 zaliczone, 1 pominięty, 0 niepowodzeń).

## Verification checks

### Attempt 1

Maszyna: UM760 (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD: `d383a24dfd7d5d271d3a0991e99683eb0ade0f94`. Czas: 2026-11-28 18:38. Drzewo robocze było czyste przed zapisem tej sekcji.

| Scenariusz | Polecenie lub działanie | Kto | Wynik | Dowód |
|---|---|---|---|---|
| `git diff --stat 46b9670` bez `runtime/focus.ts`, `src/`, `config\` | `git diff 46b9670 --stat` | this stage | pass | 22 pliki; tylko pliki z Tasks i plan; `src/`, `config\` i `focus.ts` poza listą |
| `npm run contracts`, `typecheck`, `npm test` | w `web/` | this stage | pass | kody 0, 0, 0; 58 plików, 2306 testów (w tym nowe `watch-volume.test.ts` i `watch-timeline.test.ts`) |
| `check-watch-keys-prompt`, `check-dpad-verdict`, `check-dpad-title-steps`, `check-dpad-login-step` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<skrypt>.ps1` | this stage | pass | każdy kod 0 |
| `tools/run-all-check-selftests.ps1` w 5.1 | jak wyżej | this stage | pass | kod 0 |
| `tools/run-all-check-selftests.ps1` w pwsh 7 | `pwsh -NoProfile -File ...` | this stage | could-not-run | polecenie skończyło się w tle, ale odczyt jego pliku wyjścia został odrzucony i sesja stanęła; kod wyjścia nie jest potwierdzony (dev #1 zapisał 0 w 5.1 i pwsh) |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` | jak wyżej | this stage | pass | `publish=0` |
| Mutacja gałęzi `volume` w `panelKey` i gałęzi osi w `barAction` daje FAIL | — | — | could-not-run | nie uruchomiono; zapis dev #1 mówi o FAIL po mutacji i PASS po cofnięciu (nie sprawdzony przez ten etap) |
| `tools/check-netflix-dpad.ps1` (krok 14c, rekordy D4; powtórzenie przy `[16] inputHookReregistered`) | — | — | could-not-run | nie uruchomiono: etap stanął po odrzuceniu wywołania narzędzia, zanim zaczęły się żywe kontrole |
| `tools/check-netflix-pause.ps1` | — | — | could-not-run | jak wyżej |
| `tools/check-smoke.ps1` (`--smoke netflix`) | — | — | could-not-run | jak wyżej; dev też go nie uruchomił (odmowa uprawnienia w jego sesji), więc nadal brak dowodu |
| `dotnet test MediaStation.slnx` | — | dev #1 | not-applicable | rekord dev: kod 0 (5443 zaliczone); C# bez zmian w diffie; nie powtarzano |
| `repeat` na osi i suwaku, granice, pilot | — | — | not-applicable | jak w planie: sprawdza Vitest (pass wyżej), pilot idzie do odbioru na UM760 |

Żywe kontrole nie zostały uruchomione. Powód: po odrzuconym wywołaniu narzędzia sesja zatrzymała się i nie podjęła ich z własnej decyzji. To nie jest wynik kontroli, tylko jej brak.

Verification verdict: could-not-run

### Attempt 2

Maszyna: UM760 (host MEDIASTATION, płyta F7BSI, model EliteMini Series). HEAD: `c138b4a3610035a29b251adedde045578f1733c2`. Czas: 2026-11-28 17:40–18:02. Zgoda na żywe kontrole: Orchestrator, 2026-11-28 (auto). Żadne okno uprawnień nie zostało odrzucone w tym podejściu.

| Scenariusz | Polecenie lub działanie | Kto | Wynik | Dowód |
|---|---|---|---|---|
| `tools/run-all-check-selftests.ps1` w pwsh 7 | `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` | this stage | pass | kod 0 (uzupełnia could-not-run z podejścia 1; 5.1 i reszta komend bez zmian z podejścia 1: pass) |
| Mutacja gałęzi `volume` w `panelKey` (`volumeStep` zastąpione `'none'`) i gałęzi osi w `barAction`/`timelineKey` (`player(key)` zastąpione `'none'`), potem `npm test` | edycja, `npm test` w `web/`, cofnięcie pliku w `finally` | this stage | pass | mutacja `volume`: `watch-volume.test.ts` 9 z 23 FAIL, `check-watch-prompt.test.ts` 1 FAIL; mutacja osi: `watch-timeline.test.ts` 8 z 20 FAIL, `check-watch-prompt.test.ts` 1 FAIL; po cofnięciu `git status` czysty |
| `tools/check-netflix-dpad.ps1` (krok 14c, rekordy D4) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | this stage | pass | kod 0, `VERDICT PASS`, bez `[16] inputHookReregistered`. Katalog: `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261128-174820` (`measurements.jsonl`, `watch-volume.png`, `watch-bar.png`). `watch-keys-volume-open`: ring `inset` na `scrubber`, `panelKind` `volume`, `volume` 1 i `muted` false jak przed. `-volume-hold`: `panelHeld` true. `-volume-keys`: `none` ×3. `-volume-step`: ↓ → 0,9029, ↑ → 1, `volumeRestored` null, `muted` bez zmiany. `-volume-back`: ring na `control-volume-high`, `volume` 1, `muted` false. `watch-keys-timeline-up`: `ring`, `ringUia` `timeline`, drugi ↑ `none`. `-timeline-seek`: `ArrowRight` t 257,13 → 265,22 i `ArrowLeft` → 252,17, oba `player`, ring na osi, `trustedKeys` tylko `ArrowRight`, `ArrowLeft`. `-timeline-down`: `ring`, ring na `control-volume-high`. `volumeStopped`, `timelineStopped`, `panelStopped`, `nextStopped` 0. Uwaga: po ←  pozycja wyszła 4,96 s przed `t0` (Netflix cofa o ok. 13 s po skoku +8 s); kontrola nie wymaga dokładnego powrotu dla ←, pauza i ring bez zmian. |
| `tools/check-netflix-pause.ps1` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` | this stage | pass | kod 0, `VERDICT PASS`, krok 8e zielony (bez powtórzenia). Katalog: `netflix-pause-evidence-20261128-175445` |
| `tools/check-smoke.ps1` (`--smoke netflix`, kopia profilu) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` | this stage | pass | kod 0, `VERDICT PASS`, dwa przebiegi `--smoke netflix` z kodem 0, zrzuty `watching-1.png` i `watching-2.png`. Katalog: `smoke-evidence-20261128-180023` |
| Pozostałe wiersze podejścia 1 (diff, npm, 4 skrypty kontroli, 5.1, `dotnet publish`, `dotnet test` z rekordu dev, `repeat`/granice/pilot) | bez zmian | podejście 1 / dev #1 | bez zmian | HEAD tego podejścia różni się od HEAD podejścia 1 tylko o commity planu i metryk (`983bb56`, `c138b4a`); kod produktu bez zmian |

Głośność i prędkość po przebiegu: `volume` 1 i `muted` false przed i po kroku 14c (rekordy `-volume-open` i `-volume-back`); żywe kontrole kończą w pauzie.

Verification verdict: pass