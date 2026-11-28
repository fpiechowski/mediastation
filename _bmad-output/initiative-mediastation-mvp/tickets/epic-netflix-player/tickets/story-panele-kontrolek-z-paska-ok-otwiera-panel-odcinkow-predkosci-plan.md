---
title: 'Panele kontrolek z paska: OK otwiera panel odcinków, prędkości i dźwięku i napisów, Back wraca na przycisk paska'
type: 'feature'
ticket: '7'
created: '2026-11-28'
status: 'built'
baseline_revision: '46f6b58e05b408cedd0407efbc142356e37e26b2'
route: 'full'
route_source: 'pinned'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      Sposób ukrycia listy sezonów (lub odcinków) przez Netflixa po OK na `episode-pane-back` i na sezonie nie jest zmierzony; `paneShown` zna tylko `visibility: hidden` i miejsce poza korzeniem.
    evidence: |-
      Żywy krok 14c zmierzył tylko stan po otwarciu (`episodeShown` true, `seasonShown` false). Wybór pozycji na koncie jest zakazany (Notes epiki 2026-11-27), więc ukrycie po `episode-pane-back` zna tylko makieta Vitest. Gdyby Netflix chował listę przez `display: none`, obie listy przeszłyby test i wygrałyby odcinki (D4), a ring po przejściu do sezonów zostałby na ukrytej pozycji.
    location: >-
      web/page/drivers/netflix/watch-panel-kinds.ts, visibleEpisodeList
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Po 13.6 OK na przyciskach odcinków i prędkości paska nic nie robi (`none`), a z panelami pasek się nie trzyma, a panel zamknięty przez Netflixa nie oddaje ringu przyciskowi (W7). CAP-8 na `watch` wymaga, żeby pilot doszedł do każdego panelu paska.

**Approach:** Kontroler panelu z 12.9 obsługuje trzy rodzaje panelu: dźwięk i napisy (`click()`), odcinki i prędkość (najechanie wskaźnikiem), każdy z własnymi pozycjami, ruchem (W3), wyborem (W4) i ringiem `inset` (W9). Pasek otwiera panel przez OK, trzyma się przy otwartym panelu (W11), przyjmuje ring po Back (W5) i po zamknięciu panelu przez Netflixa (W7). Krok 14c kontroli D-pada dostaje panel prędkości i panel odcinków (otwarcie, ruch, Back, bez wyboru pozycji).

## Boundaries & Constraints

**Always:**
- Łańcuch W6 bez zmian: `soleTargets`, nakładka, panel, pasek z ringiem, przycisk pominięcia, oglądanie (AD-6 „Pierwszeństwo (W6)”).
- Otwarcie (AD-6 „OK na kontrolce”, decyzja 13.3 D2): odcinki i prędkość sekwencją najechania na przycisku (`pointerover`, `pointerenter`, `mouseover`, `mouseenter`, `pointermove`, `mousemove`, `buttons: 0`), bez `click()`; dźwięk i napisy `click()` jak w 12.9. Zamknięcie (Back, nakładka, `onPause`): zdarzenia opuszczenia na korzeniu panelu i na jego przycisku, dla każdego rodzaju.
- Wybór (W4): pozycja prędkości i pozycja dźwięku i napisów `click()`; pozycja panelu odcinków (`episode-pane-back`, sezon, odcinek) pełna sekwencja wskaźnika w środku pozycji (najechanie, `pointerdown`, `mousedown`, `pointerup`, `mouseup`, `click`; `buttons: 1` tylko między `down` a `up`).
- Każda pozycja panelu ma ring `inset` przez `withoutScroll` (W9); przewija się tylko lista panelu, nie strona i nie obraz.
- Tylko niezaufane zdarzenia myszy i wskaźnika. Zaufane klawisze dalej tylko `Space`, `ArrowLeft`, `ArrowRight` (AD-1). `actionResult` z zamkniętej listy: `panel` przy otwarciu i wyborze, `ring` albo `none` przy ruchu (AD-7).
- Zachowaj CRLF. Commity po ścieżkach, po angielsku. Kod i komentarze po angielsku.
- Żywe przebiegi w granicach konta epiki (Notes 2026-11-27): kafelek kontroli albo kopia profilu, tytuł tylko z `progress-card`, pauza i powrót pozycji na końcu.

**Never:**
- Na żywo: bez kliku `control-next`, bez OK i bez żadnego zdarzenia wskaźnika na pozycji panelu odcinków, bez OK na pozycji panelu prędkości oraz dźwięku i napisów. Wybór pozycji, `episode-pane-back`, sezony i start innego odcinka sprawdza tylko Vitest.
- Bez panelu głośności, suwaka i OK na głośności (zostaje `none`, wpis 13.8). Bez osi czasu (13.8), bez pamięci ostatniej kontrolki i zmian `onPause` poza zamknięciem każdego rodzaju panelu (13.9).
- Bez nowego zaufanego klawisza, metody CDP, nowej wartości `PageActionTarget`, zmiany kontraktu Core i bez niezaufanych zdarzeń klawiatury.
- Nie zmieniaj silnika fokusu (`runtime/focus.ts`), `PROMPTS` i `OVERLAY_MAIN` w `watch-dom.ts`. `CHROME` dostaje tylko korzenie nowych paneli (D2).
- Nie dotykaj `config\` użytkownika, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów, release'ów. Nie ustawiaj `hitl`.

## I/O & Edge-Case Matrix

„Panel” bez nazwy to każdy z trzech rodzajów. Ring w panelu zawsze `inset`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| OK na prędkości | ring paska na `control-speed`, `watch-speed.html` | najechanie na przycisk, 0 `click()` na nim, `panel`; ring na `playback-speed-item-active` | panel nie przychodzi w 2 s → ring zostaje na przycisku, następne OK otwiera znowu |
| OK na odcinkach | ring na `control-episodes`, `watch-episodes.html` | najechanie, 0 `click()`, `panel`; ring na `episode-pane-item` z `episode-pane-item-now-playing` | jak wyżej |
| OK na dźwięku i napisach | ring na `control-audio-subtitle` | jak w 13.6 (`click()`, ring na wyborze napisów) | — |
| Drugie OK w czasie otwierania | panel jeszcze nie narysowany | `none`, bez drugiego najechania ani kliku | — |
| Ruch w prędkości | ring na pozycji | ←/→ po pozycjach bez zawijania (`ring`, na końcu `none`); ↑/↓ `none` | — |
| Ruch w odcinkach | ring na odcinku | ↑/↓ po `episode-pane-back` i odcinkach widocznej listy bez zawijania; ←/→ `none`; lista przewija się tak, że pozycja jest cała widoczna | — |
| OK na pozycji prędkości | ring na nieaktywnej pozycji | 1 `click()`, `panel`; panel zostaje; ring na wybranej pozycji także po przerysowaniu (`-active` na niej) | OK na aktywnej: `click()` jak klik w Netflixie, nic się nie zmienia |
| OK na `episode-pane-back` | ring na niej | pełna sekwencja wskaźnika, `panel`; gdy Netflix pokaże sezony: ring na sezonie z `aria-selected="true"` (bez niego na pierwszym) | — |
| OK na sezonie | ring na sezonie | sekwencja, `panel`; gdy Netflix pokaże odcinki: ring na odcinku, który gra, a w innym sezonie na pierwszym `episode-pane-item` | — |
| OK na odcinku (tylko Vitest) | ring na innym odcinku | sekwencja, `panel`; ring panelu i stan paska znikają bez przejęcia z W7 (D6) | — |
| Pasek przy panelu (W11) | panel otwarty, bez klawisza 10 s (fałszywy zegar) | ruch na `player` co ≤ 1 s przez cały czas, każdy w innym punkcie; ring zostaje w panelu | — |
| Back w panelu (W5) | każdy panel, bez nakładki | zdarzenia opuszczenia na korzeniu i przycisku, ring na przycisku tego panelu na pasku, `handled: true`, licznik chowania od nowa | przycisk niewidoczny → ring w pierwszym tiku z przyciskiem (jak 13.6) |
| Netflix zamyka panel (W7) | panel z ringiem znika bez Back | ring na przycisku tego panelu, gdy jest widoczny, licznik od nowa; bez widocznego przycisku ring znika | przy nakładce ring na nakładce (W6) |
| Nieudane zamknięcie (DW-201) | po Back panel zostaje w DOM także po ponowieniu | panel bez ringu nie bierze klawiszy (działają według paska); OK na jego przycisku bierze go z ringiem bez nowego otwarcia; Back na pasku chowa pasek, drugie Back `history.back` | OK na przycisku innego panelu otwiera tamten |
| Nakładka przy panelu (W6) | panel otwarty, nakładka się pokazuje | panel zamknięty, ring na głównej akcji nakładki, ruch paska się kończy | — |
| `onPause` przy panelu (W8) | każdy panel | panel zamknięty zdarzeniami opuszczenia, bez ringu | — |
| Przyciski panelu nie są nakładką | otwarty panel prędkości albo odcinków | `overlayButtons` puste (pozycje `role="button"` i przyciski w odcinkach są w `CHROME`) | — |
| Panel odcinków przy filmie | brak `control-episodes` | ring pomija miejsce (13.6), OK nie otwiera niczego | — |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md). Wszystkie pliki niżej mają CRLF.

Fakty z pomiaru 13.1 (`## Wynik pomiaru` planu 13.1) i z surowego zrzutu `%LOCALAPPDATA%\MediaStation\logs\watch-bar-probe-20261127-231123\panel-*.html` (sprawdzone 2026-11-28, tylko struktura):
- Prędkość: korzeń `watch-video-speed-controls` > `playback-speed`; 5 × `div[role="button"]` `playback-speed-item`, aktywna ma `data-uia="playback-speed-item-active"`; handler `onClick`. Po najechaniu zamyka ją opuszczenie przycisku, po `click()` opuszczenie korzenia.
- Odcinki: korzeń `selector-episode`; `season-pane` z `season-pane-item-<id>` (`role="option"`, obecny sezon `aria-selected="true"`) i `episode-pane` z `episode-pane-back` i `episode-pane-item` (`role="option"`, grający ma `aria-selected="true"` i potomka `episode-pane-item-now-playing`). Oba panele są w DOM naraz; na zrzucie ekranu widać tylko listę odcinków, a sposobu ukrycia listy sezonów zrzut nie ma (CSS w CSSOM). Pozycje mają tylko `onPointerDown`. W `episode-pane-item` są elementy `button` (`button:-` w `results.json`). Po najechaniu zamyka panel opuszczenie przycisku.
- Fixture `watch-episodes.html` nie ma `role="option"` ani `aria-selected`: sanitizer je usuwa.

Driver Netflixa:
- `web/page/drivers/netflix/watch-panel-kinds.ts` (nowy, CRLF, liść: import tylko z `watch-dom.ts`) -- tabela rodzajów z D1: korzeń, przycisk, miejsce paska (`BarSlot`), sposób otwarcia, pozycje, pozycja startowa, ruch klawiszem, wybór, kontener przewijania.
- `web/page/drivers/netflix/watch-panel-controller.ts` -- dziś tylko dźwięk i napisy (`PANEL_BUTTON` l. 9, `PANEL_ITEM` l. 10, `columnHome`, `panelHome`, `panelKey` l. 193). Uogólnij na rodzaje z `watch-panel-kinds.ts`: `openPanel(document)` zwraca otwarty panel każdego rodzaju (z rodzajem); `openPanelFromBar(document, focus, kind)` (l. 175) otwiera przez `click()` albo najechanie; `failedClose` tylko panel tego samego rodzaju; `panelOpening.clicked` → „otwarcie wysłane” dla obu sposobów; `ringPanel` l. 138 i `panelKey` przez rodzaj; `ringPanelItem` l. 94 przewija kontener rodzaju; `closePanel` l. 124 wysyła opuszczenie na korzeń i na przycisk (AD-6); `syncPanel` l. 248 zwraca rodzaj panelu, który zniknął bez zamknięcia przez driver, gdy miał ring (W7), inaczej `null`. Pozostała logika 12.9 i 12.14 (`panelClosing`, ponowienie, `panelDismiss`, zegar widoczności) bez zmian.
- `web/page/drivers/netflix/watch-dom.ts` -- `CHROME` l. 16: dodaj korzenie `[data-uia="selector-episode"]` i `[data-uia="watch-video-speed-controls"]` (D2). Stała `PANELS` (selektor korzeni wszystkich trzech rodzajów) obok `PANEL`. `dispatchMouse` l. 55 dostaje opcję `buttons` (domyślnie 0) dla sekwencji wyboru w odcinkach; albo nowa funkcja `pressPointer(element)` tu, z kolejnością z Always.
- `web/page/drivers/netflix/watch-bar-controller.ts` -- `barAction` l. 160–172: OK na `episodes`, `speed`, `audio-subtitle` → `openPanelFromBar(document, focus, slot)`; `volume` dalej `none` (13.8). `syncBar` l. 179–184: przy otwartym panelu ruch co `BAR_NUDGE_MS` bez limitu `BAR_HOLD_MS` i bez zejścia po `BAR_RING_MS` (W11), stan paska bez ringu; nowy eksport `ringBarButton(document, focus, slot)` dla W7: ring na widocznym przycisku miejsca, `keyAt = now`, ruch; bez widocznego przycisku nic. Komentarze l. 160–161 i nagłówek: stan po 13.7.
- `web/page/drivers/netflix/driver.ts` -- `onTick` l. 711–725: wynik `syncPanel`; bez nakładki i z rodzajem zgubionego panelu → `ringBarButton` przed `syncBar`. `onBack` l. 740–747: `showBar(document, focus, <miejsce rodzaju panelu>)` zamiast stałego `'audio-subtitle'`. `onPause` l. 781: każdy rodzaj panelu (`PANELS`). Nagłówek l. 10–13: panele odcinków i prędkości. `onAction` bez zmian w kolejności.
- `web/scripts/sanitize-fixture.mjs` l. 122–130 i `web/page/drivers/netflix/fixture-guard.ts` l. 147–153 -- zamknięte zbiory: `role` + `option`, nowy `aria-selected` (`true`, `false`), z komentarzem: driver po nim poznaje obecny sezon (W3). Testy obu: `sanitize-fixture.test.ts`, `fixture-guard.test.ts`.
- `web/page/drivers/netflix/fixtures/watch-episodes.html` -- `role="option"` i `aria-selected` na `season-pane-item-*` (`true` na `season-pane-item-11`), `episode-pane-back` i `episode-pane-item` (`true` na pozycji z `now-playing`), jak w surowym zrzucie; reszta bez zmian. `watch-bar-fixtures.test.ts`: asercja obecnego sezonu i grającego odcinka.

Testy Vitest (CRLF):
- Nowy `web/page/drivers/netflix/watch-panels.test.ts` (wzór: `watch-panel.test.ts` l. 1–200: cały runtime, `deliver`, tik, fałszywy zegar, makieta Netflixa, `layout`). Makieta: najechanie na `control-speed`/`control-episodes` rysuje panel z szablonu fixture'a (opóźnienie konfigurowalne), opuszczenie przycisku albo korzenia usuwa go po `CLOSE_MS`; `click()` na pozycji prędkości przenosi `-active`; `pointerdown` na `episode-pane-back` chowa `episode-pane` i pokazuje `season-pane` (`style.visibility`), na sezonie odwrotnie, na odcinku zapisuje wybór. Przypadki każdego wiersza macierzy, kolejność i `isTrusted: false` każdego zdarzenia, `buttons` w sekwencji, 0 `trustedKey`.
- `watch-bar.test.ts` l. 487 (`it.each` OK na głośności, odcinkach, prędkości → `none`): zostaje tylko głośność; odcinki i prędkość przechodzą do `watch-panels.test.ts`.
- `watch-panel.test.ts` -- regresja 12.9, 12.14, 13.6 bez zmian zachowania; dopisz W7 (Netflix zamyka panel → ring na `control-audio-subtitle`) i W11 (ruch paska przy otwartym panelu). Zmiany oczekiwań tylko tam, gdzie W7 i W11 zmieniają wynik.
- `check-watch-panel.test.ts` -- nowe pola sondy z D7 na `watch-speed.html` i `watch-episodes.html`.

Kontrola D-pada (krok 14c, D7):
- `tools/check-netflix-dpad/steps-14-watch-panel.ps1` -- po (8) Back z panelu dźwięku i napisów: części prędkości i odcinków z D7, potem (9) Back na pasku jak dziś. Limit 600 linii na plik (`tools/check-dpad-verdict.ps1`): przy przekroczeniu nowy plik kroku, wpis w `$dpadFiles` i dot-source w `tools/check-netflix-dpad.ps1` jak w 13.6.
- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchProbeTemplate` l. 282–304: pola z D7. Strażnik `$WatchPromptGuardTemplate` l. 352–390: zatrzymuje i liczy w `panelStopped` także `click` na `playback-speed-item*` oraz `pointerdown`, `mousedown` i `click` na pozycjach `selector-episode`.
- `tools/check-watch-keys-prompt.ps1` -- symulowany odtwarzacz: panel prędkości i odcinków (otwarcie, ruch, Back) i przypadki zatrzymań nowych części.

Dokumenty (stan kodu i wynik pomiaru, reguły bez zmian):
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- l. 219 (stan kodu 13.6), l. 228 („Czy panel otwarty najechaniem stoi przy ruchu paska, nie jest zmierzone …”): stan po 13.7 i wynik żywego pomiaru z D7.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- l. 200 „Stan drivera”: stan po 13.7.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-198 i DW-201: `Update 2026-11-28 (auto), Dev 13.7`.
- Świeży worktree: `web/node_modules` nie istnieje, więc najpierw `npm ci` w `web/`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts`, ich testy, `web/page/drivers/netflix/fixtures/watch-episodes.html`, `watch-bar-fixtures.test.ts` -- `role="option"` i `aria-selected` według Code Map -- obecny sezon i grający odcinek w fixture'ze (W3).
- [ ] `web/page/drivers/netflix/watch-dom.ts` -- `CHROME` z korzeniami nowych paneli, `PANELS`, wybór wskaźnikiem z `buttons` -- D2, AD-6.
- [ ] `web/page/drivers/netflix/watch-panel-kinds.ts`, `web/page/drivers/netflix/watch-panel-controller.ts` -- rodzaje paneli według D1, D3, D4, D6 -- W3, W4, W7, W9, AD-6 „OK na kontrolce”.
- [ ] `web/page/drivers/netflix/watch-bar-controller.ts` -- OK otwiera panele, trzymanie przy panelu, `ringBarButton` -- W1, W5, W7, W11.
- [ ] `web/page/drivers/netflix/driver.ts` -- `onTick`, `onBack`, `onPause`, nagłówek według Code Map -- W5, W6, W7, W8.
- [ ] `web/page/drivers/netflix/watch-panels.test.ts`, `watch-bar.test.ts`, `watch-panel.test.ts`, `check-watch-panel.test.ts` -- przypadki każdego wiersza macierzy z fałszywym zegarem i makietą Netflixa -- dowód na fixture'ach.
- [ ] `tools/check-netflix-dpad/steps-14-watch-panel.ps1` (albo nowy plik kroku), `tools/check-netflix-dpad/page-expressions.ps1`, `tools/check-watch-keys-prompt.ps1`, w razie podziału `tools/check-netflix-dpad.ps1` -- krok 14c według D7 i self-test -- verify wpisu.
- [ ] Żywe przebiegi w etapie dev (raz; nowe części kroku 14c biegną na żywo już w dev): po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei `tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-smoke.ps1`; w Implementation Notes: maszyna, kod wyjścia, katalog dowodów, wynik `panelHeld` z D7, czerwone kroki z D8. Gdy `panelHeld` jest `false`, D5.
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- stan kodu, wynik pomiaru najechania i `Update` DW-198, DW-201 według Code Map -- opis zgodny z kodem.

**Acceptance Criteria:**
- Given gałąź po zmianach, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then każde kończy się kodem 0, a wypis Vitest ma przypadki każdego wiersza macierzy w `watch-panels.test.ts` oraz przypadki W7 i W11 w `watch-panel.test.ts`.
- Given chwilowe usunięcie gałęzi `episodes` i `speed` z OK w `barAction` (jak w 13.6), when `npm test`, then przypadki otwarcia, ruchu i Back w `watch-panels.test.ts` dają FAIL; po cofnięciu PASS.
- Given gałąź po zmianach, when biegną `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, then każdy kończy się kodem 0.
- Given aplikacja z gałęzi na bieżącej maszynie, when biegnie `tools/check-netflix-dpad.ps1`, then kod 0, a dowody mają rekordy kroku 14c z D7: panel prędkości otwarty przez OK na `control-speed` z ringiem `inset` na aktywnej pozycji, panel stoi 3 s przy ruchu paska (`panelHeld` true), ruch ringu po pozycjach, `rate` przed i po bez zmian, Back stawia ring na `control-speed`; to samo dla odcinków z ringiem na grającym odcinku i Back na `control-episodes` (albo rekord `watch-keys-episodes-skipped` przy filmie); `panelStopped` 0 i `nextStopped` 0; albo tylko czerwony krok z D8.
- Given aplikacja z gałęzi, when biegną `tools/check-netflix-pause.ps1` i `tools/check-smoke.ps1`, then każdy kończy się kodem 0 albo tylko czerwonym krokiem z D8.
- Given `git diff --stat 46f6b58e05b408cedd0407efbc142356e37e26b2`, when czytasz liczby linii, then każdy zmieniony plik pokazuje tylko zmienione linie (CRLF), a `runtime/focus.ts`, `src/` i `config\` nie są na liście.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), sprawdzone poleceniem z AGENTS.md. Etap dev (Dev 13.7), 2026-11-28 i 2026-11-29 (wznowienie po przerwanej sesji).

- Rodzaje paneli: nowy `watch-panel-kinds.ts` (tabela D1: korzeń, przycisk, sposób otwarcia, pozycje, start, ruch, kontener przewijania); `watch-panel-controller.ts` uogólniony na trzy rodzaje (`openPanelFromBar(document, focus, kind)`, `closeOpenPanels`, `syncPanel` zwraca rodzaj panelu zamkniętego przez Netflixa). `watch-dom.ts`: `PANELS`, `EPISODES_PANEL`, `SPEED_PANEL` w `CHROME` (D2), `HOVER_EVENTS`, `pressPointer`, parametr `buttons` w `dispatchMouse`.
- Pasek: `barAction` otwiera panele odcinków i prędkości; `syncBar` trzyma pasek przy otwartym panelu bez limitu (W11); `ringBarButton` dla W7. `driver.ts`: `onTick` (W7), `onBack` (miejsce rodzaju panelu), `onPause` (`closeOpenPanels`).
- D6: OK na `episode-pane-item` zamyka panel jak wyjście użytkownika, bez W7.
- Fixture `watch-episodes.html`: `role="option"` i `aria-selected` (sanitizer i strażnik: zbiory zamknięte).
- Narzędzia: krok 14c ma części prędkości i odcinków (`Test-WatchSidePanel`, `Test-WatchSideKind` w `steps-14-watch-panel.ps1`, 408 linii < 600), sonda i strażnik w `page-expressions.ps1` (strażnik zatrzymuje też klik na prędkości i `pointerdown`, `mousedown`, `click` na pozycjach odcinków), samotest `check-watch-keys-prompt.ps1` z 9 nowymi przypadkami (stuby `Start-Sleep` nie czekają, bo bez tego przebieg trwał minuty).
- Wyniki testów: `npm run contracts`, `typecheck` kod 0; `npm test` 56 plików, 2258 testów; `watch-panels.test.ts` 37 testów; mutacja AC2 (wycięcie gałęzi `episodes` i `speed` z OK) daje 34 FAIL z 37, po cofnięciu PASS. `dotnet test MediaStation.slnx`: 5443 zaliczone, 0 niezaliczonych. `check-watch-keys-prompt`, `check-dpad-verdict`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-checks-module`, `check-run-entries` kod 0 (5.1 i pwsh 7), `run-all-check-selftests.ps1` 24 kontrole x 2 edycje PASS (po ostatniej zmianie `check-netflix-dpad -SelfTest` ponownie PASS w 5.1 i 7: 370 przypadków).
- Żywe przebiegi (po `dotnet publish` z gałęzi, UM760):
  - `tools/check-netflix-dpad.ps1`: przebieg 1 przerwany w kroku 2 (okno Nimbalyst przejęło pierwszy plan, `inject-power` i „shell is not in the foreground”); przebieg 2 to samo (klawisze nie dochodziły do strony). Przebieg 3 (`netflix-dpad-evidence-20261128-123814`): krok 14c zielony, jedyny problem `[16] unexpected log warn: inputHookReregistered` (`silentHold`, strażnik haka; `src/` bez zmian; ostrzeżenie było też o 08:20 przed zmianami 13.7). Przebieg 4 (`netflix-dpad-evidence-20261128-124429`): `VERDICT PASS`, kod 0.
  - `panelHeld` (D7): prędkość true, odcinki true (oba przebiegi z 14c). Ring prędkości na pozycji `active`, ring odcinków na `episode-pane-item` z `nowPlaying` true, `episodeShown` true i `seasonShown` false po otwarciu, `rate` 1 przed, w trakcie i po, `handled: true` przy obu Back, 0 nowych `pageScreen`, Back stawia ring na `control-speed` i `control-episodes`, `panelStopped` 0, `nextStopped` 0. D5 nie zaszło (zapas `click()` niepotrzebny). `watch-keys-paused-left` (DW-156) nie wystąpił.
  - `tools/check-netflix-pause.ps1`: przebieg 1 (`netflix-pause-evidence-20261128-125030`) czerwony: `loading` i `return-in-wait` „no video to resume 20 s after the return, none in 40 s (video False, onWatch True, view True, hellos +0, last screen none)` (sygnatura DW-255, tym razem w krokach 8 i 8b, nie 8e) oraz `restore` (pozycja odcinka na koncie, 257,13 s przed przebiegiem). Przebieg 2 (`netflix-pause-evidence-20261128-125454`): `VERDICT PASS`, kod 0; `restore` 259,64 s do 259,64 s (pozycja konta po przebiegu 259,64 s, przed 257,13 s: różnica z gry przebiegu 1, w granicach tej kontroli).
  - `tools/check-smoke.ps1` (`--smoke netflix`, 2 przebiegi na kopii profilu): `VERDICT PASS`, kod 0 (`smoke-evidence-20261128-130032`).
- Wybór pozycji w panelach, `episode-pane-back`, sezony, start innego odcinka i OK na `control-next`: na żywo nie dotyczy (konto); sprawdza Vitest, pilot idzie do zbiorczego odbioru.
- Sesja dev zakończyła się wcześniej po przebiegu 2 kontroli D-pada i wznowiono ją; narzędzie `tools/_dbg_selftest.ps1` (pomocnicze) usunięte.

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 23 findings — high 0, medium 1, low 9, false 11, maybe-false 2 (findings of one root cause share a row)
- findings:
  - `[low]` `[reject]` Blind: no episodes variants of the sim cases (`speed-not-held`, `-rate-changed`, `-back-no-ring`) — `Test-WatchSideKind` is one function over a kind table, so only the table differs; the episodes table is covered by `episodes-not-opened`, `-ring-off`, `-skipped` and `side-panels-whole`. Not worth more cases.
  - `[low]` `[patch]` Blind: the film branch returns before `watch-keys-panel-held` — fixed: the record is written with `episodes = $null` before the return.
  - `[false]` `[reject]` Blind: film detection reads one DOM and may misfire — an unreadable read or an empty `controls` runs the episodes part, which fails loudly (problem and `watch-panel:` stop), never silently; no account risk because no OK goes before the ring reaches `control-episodes`.
  - `[false]` `[reject]` Blind: `$window` and `$Kind` taken by dynamic scope — the same pattern as `Test-WatchPanel` in 13.6, and the live runs read both correctly.
  - `[false]` `[reject]` Blind: output pollution of `Test-WatchSideKind` — the live records show `speed: True`, `episodes: True` (booleans), the helpers write to the pipeline only through `Write-Host`/`Add-Jsonl` into variables.
  - `[false]` `[reject]` Blind: global `Start-Sleep` stub spins — the stub `Wait-For` tries 4 times, not against a wall clock, so nothing spins.
  - `[low]` `[reject]` Blind: probe rule (`paneShown`) copied by hand from TypeScript — a second source of the D4 rule; the probe is the live measure of that very rule, and the Vitest checks cover three configurations. Direct sharing is impossible between a page expression and the driver.
  - `[low]` `[reject]` Blind: `panelKindOf` falls back to `audio-subtitle` — all roots in `PANELS` have an entry; 13.8 adds the volume entry together with its root, and the fallback cannot be reached today.
  - `[false]` `[reject]` Blind: the weakened `watch-bar.test.ts` moves test — the W11 interval and the stop after Back are asserted in `watch-panels.test.ts` and `watch-panel.test.ts`.
  - `[false]` `[reject]` Blind: `it.each` with one element, `kind.root.slice(11, -2)`, positional `buttons` argument — style only, no named harm.
  - `[maybe-false]` `[reject]` Blind: guard misses `pointerup`, `mouseup`, `keydown` — the driver sends no keyboard event, and the items react to `pointerdown` and `click` (13.1); `pointerup` and `mouseup` alone start nothing. A low at most.
  - `[low]` `[reject]` Blind: `aria-selected` on episodes and `episode-pane-back` is unused — it is what the raw dump holds (13.1), and the sanitizer keeps one closed set for the attribute.
  - `[low]` `[reject]` Blind and Edge: the single `panelClosing` slot, so `closeOpenPanels` (W8) and a stuck panel of another kind lose the retry and the exclusion of the earlier panel — real in code, but it needs two panels in the DOM at once and a failed close, which no live run has shown (DW-201); the fix (a set of closed panels) adds state that 12.14 did not need. Recorded under DW-201 update as a known limit; not graded `medium` for the build because the consequence is one more Back.
  - `[low]` `[patch]` Blind: the new test title in Polish — changed to English.
  - `[maybe-false]` `[defer]` Edge: `visibleEpisodeList` with a pane hidden by `display: none` or `aria-hidden` — the hiding method after `episode-pane-back` is unmeasured; deferred in the plan frontmatter, `medium (unverified)`.
  - `[false]` `[reject]` Edge: `openByButton` rings a panel of another kind — `ringPanel` is called with the kind of the panel that was found, and the panel of another kind that Netflix drew belongs to the user's own mouse.
  - `[false]` `[reject]` Edge: `syncBar` holds the bar with no ceiling — that is W11 (bar holds while a panel is open); a panel the driver closed is excluded from `openPanel`.
  - `[false]` `[reject]` Edge: film detection and `rate` null — as above; a null `rate` is not equal to any number, so the comparison raises a problem, not a pass.
  - `[medium]` `[patch]` Verification gap: no test of the new blocks of the guard (click on a speed, `pointerdown`/`mousedown`/`click` on episode items, one set of listeners when put in twice) — fixed: three cases in `check-watch-prompt.test.ts` (`panelStopped` 1, 3 and 3), and the `afterEach` removes `msWatchPromptDown`.
  - `[false]` `[reject]` Intent alignment: no live result in the diff — the runs are in Implementation Notes (evidence folders named).
  - `[low]` `[reject]` Intent alignment: the live check also walks the episode panel — a superset of the intent that the guard and the Never list keep safe.
  - `[false]` `[reject]` Intent alignment: only `rate` is compared, not the account's choice — the guard stops every click on a speed and an item, and `panelStopped` is 0.
  - `[low]` `[reject]` Intent alignment: D6 closes the panel also for the episode that already plays — the same sequence as a click in Netflix, which also leaves the panel.

## Design Notes

**D1. Rodzaje paneli (2026-11-28 (auto), Plan 13.7).** Jeden kontroler, trzy wpisy tabeli; nazwa rodzaju to miejsce paska (`BarSlot`), więc pasek i panel mówią tym samym słowem:

| Rodzaj | Korzeń | Przycisk | Otwarcie | Pozycje | Start | Ruch | Kontener przewijania |
|---|---|---|---|---|---|---|---|
| `audio-subtitle` | `selector-audio-subtitle` | `control-audio-subtitle` | `click()` | `li` audio i napisów (12.9) | wybór napisów | jak 12.9 | `ul` |
| `speed` | `watch-video-speed-controls` | `control-speed` | najechanie | `[data-uia^="playback-speed-item"]` | `-active`, inaczej pierwsza | ←/→ | brak |
| `episodes` | `selector-episode` | `control-episodes` | najechanie | widoczna lista: `episode-pane-back` + `episode-pane-item` albo `season-pane-item-*` | D4 | ↑/↓ | najbliższy przodek pozycji w korzeniu z `overflow-y` `auto` albo `scroll` |

Przerysowanie: ring, który wypadł z DOM albo stoi na pozycji niewidocznej listy, wraca na pozycję startową widocznej listy (dla prędkości to pozycja `-active`, czyli wybrana; W4). Zdanie wpisu „Dzisiejsze ↓ prosto do panelu dźwięku i napisów znika” (W1) spełnił już wpis 13.6 (D1 planu 13.6); ten wpis tego nie zmienia, a test ↓ z 13.6 zostaje.

**D2. `CHROME` (2026-11-28 (auto)).** Pozycje prędkości mają `role="button"`, a pozycje odcinków mają w środku elementy `button`. Bez korzeni tych paneli w `CHROME` `overlayButtons` uznałby otwarty panel za nakładkę, a W6 zamknąłby go i dał ring „nakładce”. Dlatego `CHROME` dostaje oba korzenie; panel głośności doda 13.8. Heurystyka nakładki poza tym bez zmian.

**D3. Trzymanie i W7 (2026-11-28 (auto)).** Przy otwartym panelu `syncBar` wysyła ruch co `BAR_NUDGE_MS` bez końca (W11, AD-6 „Pokazanie i trzymanie”), na `player`, jak w 13.6. Panel z ringiem, który znika bez zamknięcia przez driver (bez `panelClosing`), to zamknięcie przez Netflixa: ring idzie na przycisk tego rodzaju, gdy jest widoczny, a licznik chowania startuje od tej chwili (jak przy Back, W5); bez widocznego przycisku ring znika. Przy nakładce wygrywa W6.

**D4. Lista odcinków (2026-11-28 (auto)).** Widoczna lista to `episode-pane` albo `season-pane`, której środek leży w prostokącie korzenia i która nie ma `visibility: hidden`; gdy obie spełniają ten warunek, `episode-pane`. Pozycje do ruchu to wszystkie pozycje widocznej listy, także przewinięte poza widok. Start: na liście odcinków odcinek z `episode-pane-item-now-playing`, a bez niego pierwszy `episode-pane-item`; na liście sezonów sezon z `aria-selected="true"`, a bez niego pierwszy (W3). Sposób ukrycia listy sezonów u Netflixa nie jest zmierzony; żywy krok D7 zapisuje `seasonShown` i `episodeShown` według tej reguły po otwarciu.

**D5. Zapas, gdy panel z najechania nie stoi (AD-6 „OK na kontrolce”).** Gdy żywy krok D7 da `panelHeld` false dla prędkości: prędkość otwiera `click()` (zamyka ją opuszczenie korzenia, pomiar 13.1), zapis w Plan Change Log i w AD-6 l. 228, drugi żywy przebieg. Gdy `panelHeld` false dla odcinków: etap dev kończy się `blocked` z pytaniem do architektury, bo panel odcinków po `click()` zamyka tylko `Escape`, którego driver nie wysyła, a zmiana sposobu zamknięcia to poprawka AD-6, nie decyzja wpisu.

**D6. OK na odcinku (2026-11-28 (auto)).** Wybór innego odcinka zmienia tytuł, a W3 mówi, że panel i pasek znikają. Driver po sekwencji wyboru na `episode-pane-item` zdejmuje ring panelu i stan paska tak jak przy wyjściu z panelu przez driver, więc W7 nie stawia ringu na `control-episodes`. OK na `episode-pane-back` i na sezonie zostawia panel otwarty.

**D7. Krok 14c: panele prędkości i odcinków (żywa kontrola).** Po (8) z 13.6 (ring na `control-audio-subtitle`): (10) → do `control-speed` (każdy klawisz zmienia `ringUia`; brak `control-speed` w rzędzie to problem); (11) OK: w 5 s `panelKind` `speed`, jeden ring `inset` na pozycji z `active` true, 0 ringów zewnętrznych, `[panel]`, `rate` jak przed; (12) 3 s bez klawisza: dalej `panelKind` `speed` i ten sam ring → `panelHeld` true; (13) ← albo → (w stronę, w której jest sąsiad) i z powrotem: ring zmienia pozycję i wraca, `[ring]`, `rate` bez zmian; (14) Back: w 3 s panel zamknięty, `ringUia` `control-speed`, `handled: true`, 0 nowych `pageScreen`, `rate` jak przed; (15) ← najwyżej 2 razy, aż `ringUia` = `control-episodes` (każdy klawisz zmienia `ringUia`); brak tej kontrolki w rzędzie (film) → rekord `watch-keys-episodes-skipped` i przejście do (9); (16) OK: w 5 s `panelKind` `episodes`, ring `inset` na `episode-pane-item` z `nowPlaying` true, `seasonShown` i `episodeShown` w rekordzie; (17) 3 s bez klawisza → `panelHeld`; (18) ↑ i ↓: ring zmienia pozycję i wraca, bez OK; (19) Back: ring na `control-episodes`, `handled: true`, 0 `pageScreen`; potem (9) Back na pasku jak dziś. Każdy klawisz przez `Press-WatchKeyDom`, bez zaufanego klawisza, `paused` i `t` bez zmian. Każdy błąd przed OK albo Back zatrzymuje krok znacznikiem `watch-panel:` (Back bez ringu to `history.back`, a OK przy ringu w panelu mógłby wybrać pozycję). Sonda dostaje: `panelKind` (`audio-subtitle`, `speed`, `episodes` albo `null`), `panelRing` z `kind` i dla prędkości `active`, dla odcinków `uia` i `nowPlaying`, pola `seasonShown`, `episodeShown` i `rate` (`video.playbackRate`); `panel` zostaje dla dźwięku i napisów. Rekordy: `watch-keys-speed-open`, `-speed-hold`, `-speed-walk`, `-speed-back`, `watch-keys-episodes-open`, `-episodes-hold`, `-episodes-walk`, `-episodes-back`; tylko `data-uia`, liczby i wartości logiczne.

**D8. Znane czerwone kroki bramek (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, wyłącznie problem `watch-keys-paused-left` (DW-156); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255), a pierwszy przebieg z czerwonym 8e powtórz raz. Krok 14 nie idzie do `$ExcludedSteps`: każdy inny problem kroku 14, także paneli, to `fail`. Ekran `limit` daje „nie dotyczy” z powodem.

## Verification

**Commands:**
- `npm ci` w `web/` (świeży worktree) -- expected: kod 0.
- `npm run contracts`, potem `npm run typecheck`, potem `npm test` w `web/` -- expected: każde kod 0.
- `dotnet test MediaStation.slnx` w katalogu repo -- expected: kod 0 (kontrakt Core się nie zmienia; bramka merge'a; znany flake DW-348 `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` tylko po porównaniu z `master`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, to samo dla `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: każdy kod 0.
- `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` w 5.1 i w `pwsh -NoProfile -File`, oraz `tools/run-all-check-selftests.ps1` w 5.1 i w pwsh 7 -- expected: każdy kod 0.
- `git diff --stat 46f6b58e05b408cedd0407efbc142356e37e26b2` -- expected: tylko pliki z Tasks i ten plan, bez pełnych przepisań (CRLF).

**E2E (fp-e2e stage):**
- Na bieżącej maszynie po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (krok 14c z D7), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (krok 5: `--smoke netflix` na kopii profilu). Oczekiwane: kod 0 albo tylko czerwony krok z D8; `VERDICT`, katalog dowodów i `panelHeld` obu paneli w planie.
- Wybór pozycji w panelach, `episode-pane-back`, sezony, start innego odcinka, OK na `control-next` i prawdziwy pilot: nie dotyczy na żywo (inny odcinek albo zmiana ustawień na koncie, Notes epiki 2026-11-27); sprawdza je Vitest, a pilot idzie do zbiorczego odbioru na UM760.

## Auto Run Result

Status: built

### Etap dev (Dev 13.7)

Etap: dev, 2026-11-28 i 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

Podsumowanie zmiany: OK na przyciskach odcinków i prędkości paska otwiera ich panel (najechanie, bez `click()`), dźwięk i napisy dalej `click()`. W każdym panelu ring `inset` chodzi po pozycjach (prędkość ←/→, odcinki i sezony ↑/↓), OK wybiera (prędkość `click()`, odcinki pełna sekwencja wskaźnika), Back zamyka panel zdarzeniami opuszczenia na korzeniu i przycisku i oddaje ring przyciskowi, panel zamknięty przez Netflixa oddaje ring przyciskowi (W7), pasek trzyma się przy otwartym panelu (W11). Krok 14c kontroli D-pada ma części prędkości i odcinków.

Pliki: `web/page/drivers/netflix/watch-panel-kinds.ts` (nowy, tabela rodzajów), `watch-panel-controller.ts` (trzy rodzaje), `watch-bar-controller.ts` (OK, W7, W11), `watch-dom.ts` (`PANELS`, `pressPointer`), `driver.ts` (tik, Back, pauza), `fixture-guard.ts` i `web/scripts/sanitize-fixture.mjs` (`role` option, `aria-selected`), `fixtures/watch-episodes.html`, testy (`watch-panels.test.ts` nowy, `watch-bar`, `watch-panel`, `check-watch-panel`, `check-watch-prompt`, `fixture-guard`, `sanitize-fixture`, `watch-bar-fixtures`), `tools/check-netflix-dpad/steps-14-watch-panel.ps1`, `steps-14-watch-keys.ps1` (opis), `page-expressions.ps1`, `tools/check-watch-keys-prompt.ps1`, architektura (stan kodu i wynik pomiaru najechania), EXPERIENCE (stan drivera), `deferred-work.md` (DW-198, DW-201).

Przegląd (4 lensy): 23 wpisy; patche: 1 `medium` (testy nowych blokad strażnika), 2 `low` (rekord `watch-keys-panel-held` przy filmie, tytuł testu po angielsku); odroczone: 1 (ukrycie list sezonów, `medium (unverified)`); odrzucone z powodem w Review Triage Log: pozostałe, w tym pojedynczy slot `panelClosing` (wymaga dwóch paneli naraz i nieudanego zamknięcia, czego żywe przebiegi nie pokazały; granica zapisana w DW-201).

`followup_review_recommended: false`: jeden patch `medium`, żaden `high`.

Weryfikacja: `npm run contracts`, `typecheck`, `npm test` (2258) kod 0; `dotnet test` 5443 zaliczone; samotesty narzędzi w 5.1 i pwsh 7; żywe: D-pad `VERDICT PASS` w przebiegu 4 (`panelHeld` true dla prędkości i odcinków, D5 nie zaszło), pauza `VERDICT PASS` w przebiegu 2 (przebieg 1 czerwony sygnaturą DW-255 w krokach 8 i 8b), smoke `VERDICT PASS`. Przebiegi 1 i 2 D-pada przerwało okno spoza aplikacji (foreground), przebieg 3 miał tylko ostrzeżenie haka wejścia (`silentHold`, krok 16).

Ryzyka: sposób ukrycia listy sezonów po `episode-pane-back` niezmierzony (deferred); pojedynczy slot `panelClosing` przy dwóch niezamkniętych panelach naraz; OK na wyborze pozycji w panelach tylko w Vitest.

### Etap planu

Etap: plan (Plan 13.7), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: high` jak we wpisie (trzy rodzaje panelu w kontrolerze z 12.9, trzymanie paska przy panelu, W7, nowe części kroku 14c żywej kontroli). Bramka READY FOR DEVELOPMENT: po jednej naprawie (nazwa rekordu w AC4, zdanie o ↓ z W1 w D1) przeszła. Decyzje (auto): D1 tabela rodzajów paneli, D2 korzenie paneli odcinków i prędkości w `CHROME` (inaczej ich przyciski byłyby nakładką W6), D3 trzymanie paska przy panelu i przejęcie ringu po zamknięciu przez Netflixa z licznikiem od nowa, D4 reguła widocznej listy w panelu odcinków, D5 zapas `click()` dla prędkości i `blocked` dla odcinków, gdy panel z najechania nie stoi przy ruchu paska, D6 OK na odcinku kończy panel i pasek bez W7, D7 krok 14c z panelami prędkości i odcinków bez wyboru pozycji, D8 znane czerwone kroki (DW-156, DW-255). Fixture `watch-episodes.html` dostaje `role="option"` i `aria-selected` z surowego zrzutu 13.1 (sanitizer je usuwał). Ostrzeżenie `oversized`. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.7` bez folderu dał „no active initiative”; z folderem epiki przeszedł. Żywe bramki raz w etapie dev według briefu, mimo kroku dołączonego skilla, który zostawia je etapowi E2E (jak w 13.5 i 13.6).

## Verification checks

### Attempt 1

Maszyna: UM760 (MEDIASTATION, F7BSI), 2026-11-28 16:22-16:50 (czas lokalny). HEAD: `864b41254fbf87cc471ba2662f9573f0ef18cff5`. Etap: Verification 13.7. Aplikacja zbudowana z HEAD (`dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0, 16:22).

| Scenariusz (verify / AC) | Polecenie lub działanie | Kto | Wynik | Dowód |
|---|---|---|---|---|
| `npm run contracts`, `typecheck`, `npm test` (AC1, verify) | w `web/` | this stage | pass | kod 0, 0, 0; 56 plików, 2258 testów; `watch-panels.test.ts` ma przypadki wierszy macierzy, `watch-panel.test.ts` ma `describe` W7 (l. 625) i W11 (l. 671) |
| Testy oparte na fixture'ach: OK otwiera panel, W3/W4, Back, W7, panel bez ringu nie bierze klawiszy | czytanie testów `watch-panels.test.ts`, `watch-panel.test.ts` | this stage (odczyt) + dev #1 | pass | testy asertują ring `inset`, 0 `click()` przy najechaniu, kolejność zdarzeń, `isTrusted: false`, ring na przycisku po Back i po zamknięciu przez Netflixa |
| AC2: mutacja (wycięcie gałęzi `episodes`/`speed` z OK w `barAction`) | rekord dev | dev #1 | pass | 34 FAIL z 37, po cofnięciu PASS (Implementation Notes); nie powtarzane (rekord pełny) |
| `dotnet test MediaStation.slnx` | rekord dev | dev #1 | pass | 5443 zaliczone, 0 niezaliczonych; `git diff --stat` nie ma `src/`, więc kontrakt Core bez zmian |
| AC3: `check-watch-keys-prompt`, `check-dpad-verdict`, `check-dpad-title-steps`, `check-dpad-login-step` | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/<x>.ps1` | this stage | pass | każdy kod 0 |
| Samotesty narzędzi | `tools/run-all-check-selftests.ps1` w 5.1 i w `pwsh -NoProfile -File` | this stage | pass | oba kod 0 |
| AC4: `tools/check-netflix-dpad.ps1`, krok 14c | żywo, UM760 | this stage | pass | kod 0, dowody `netflix-dpad-evidence-20261128-152254`; rekord `summary`: `code 0`, `problems: []`, `excluded: []`; prędkość: `watch-keys-speed-open` (panelKind `speed`, 1 ring `inset` na pozycji `active`, 0 ringów zewnętrznych, `rate` 1), `-speed-hold` `panelHeld` true, `-speed-walk` ring zmienia pozycję i wraca, `-speed-back` ring na `control-speed`; odcinki: `-episodes-open` (ring `inset` na `episode-pane-item` z `nowPlaying` true, `episodeShown` true, `seasonShown` false), `-episodes-hold` `panelHeld` true, `-episodes-walk` (↑/↓ zmiana i powrót), `-episodes-back` ring na `control-episodes`; `watch-keys-panel-held` speed true, episodes true; `rate` 1 przed, w trakcie i po. Znany czerwony `watch-keys-paused-left` (DW-156) nie dał problemu. Zrzuty: `watch-speed.png`, `watch-episodes.png`, `watch-panel.png` w katalogu dowodów |
| AC5: `tools/check-netflix-pause.ps1` | żywo | this stage | pass | kod 0, `netflix-pause-evidence-20261128-152904`, `VERDICT PASS`; znane czerwone kroki (DW-255) nie wystąpiły |
| AC5: `tools/check-smoke.ps1` (`--smoke netflix`) | żywo | this stage | pass | kod 0, `smoke-evidence-20261128-153507`, `VERDICT PASS`, 2 przebiegi |
| AC6: zakres `git diff --stat 46f6b58` | `git diff --stat`, `--numstat`, sprawdzenie CRLF | this stage | pass | `runtime/focus.ts`, `src/`, `config\` poza listą; wszystkie zmienione pliki mają CRLF w każdej linii, bez pełnych przepisań |
| Konto po przebiegu: wybór dźwięku i napisów oraz prędkość jak przed | rekordy 14c (`rate` 1 przed i po, `panelStopped`/`nextStopped` strażnika, 0 `pageScreen`) | this stage | pass | brak klików na pozycjach paneli; `restore` pauzy bez zmian pozycji (259,64 s do 259,64 s) |

Uwagi (bez wpływu na werdykt): sposób ukrycia listy sezonów po `episode-pane-back` nie jest zmierzony na żywo (konto zakazuje wyboru pozycji); to odroczona pozycja w nagłówku planu (`medium (unverified)`). Wybór pozycji, `episode-pane-back`, sezony i start innego odcinka na żywo: nie dotyczy (konto, Notes epiki 2026-11-27), sprawdza je Vitest. Pilot idzie do zbiorczego odbioru na UM760.

Verification verdict: pass