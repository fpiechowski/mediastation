---
title: 'Panel dźwięku i napisów Netflixa pilotem na `watch` (W1–W10)'
type: 'feature'
ticket: '9'
created: '2026-11-10'
status: done
baseline_revision: 'c5dd5066a8835e62786853bdb3b1f3480607451c'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: true
context:
  - '{project-root}/AGENTS.md'
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md'
warnings: ['oversized']
deferred:
  - summary: >-
      Decyzja (auto) „znane ryzyko `isTrusted` nie zachodzi dla otwarcia i zamknięcia panelu” i zastrzeżenie, że wybór pozycji (W4) nie był wykonany na żywo, są tylko w planie ticketu, nie w Notes epiki ani w notatce dla `fp-acceptance`.
    evidence: |-
      AGENTS.md każe zapisać decyzję (auto) tam, gdzie ma właściciela (Notes epiki); brief tej budowy zabrania zmian epiki, więc jak w 12.8 zapis zostaje Build leadowi (handoff, Open).
    location: >-
      tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Notes
    severity: medium
  - summary: >-
      Czy Netflix przyjmuje wybór pozycji panelu (W4) z niezaufanego `click()`, nie zmierzono na żywo; płytki odczyt handlerów `li` nie znalazł `isTrusted`.
    evidence: |-
      Brief i `verify` zabraniają zmiany wyboru napisów i dźwięku na koncie w żywych przebiegach; rozstrzygnie J5 w odbiorze epiki (↓, ↓ do napisów, OK: napisy i znacznik zmieniają się). Gdyby nie przyjmował, potrzebna poprawka AD-1/AD-7 (Known risk epiki).
    location: >-
      web/page/drivers/netflix/driver.ts, panelKey (OK)
    severity: medium (unverified)
  - summary: >-
      Netflix rysuje własną białą ramkę wokół otwartego panelu obok ringu inset na pozycji (DW-177).
    evidence: |-
      Zrzut `watch-panel.png` w `netflix-dpad-evidence-20261110-092133`; czy to jeden fokus według W9 i Accessibility Floor, ocenia odbiór.
    location: >-
      ux-mediastation/DESIGN.md, focus-ring-injected-inset
    severity: low
  - summary: >-
      Sonda pomiaru przesunęła pozycję pierwszej karty `progress-card` z ~11 s na początek odcinka (DW-168).
    evidence: |-
      `watch-panel-probe-20261110-084801`: start 0,13 s, seek na 0,13 s; użytkownik 2026-11-09 zdecydował „zostaw” dla takich przesunięć.
    location: >-
      konto Netflix, profil kafelka `netflix`
    severity: low
---

<intent-contract>

## Intent

**Problem:** Na `watch` pilot nie dochodzi do napisów ani języka dźwięku (uwaga użytkownika przy S10 i S17 odbioru epiki 7, DW-159): ↑/↓ nic nie robią, a R8 inicjatywy mówi, że D-pad wystarcza do każdej akcji.

**Approach:** Driver Netflixa buduje na `watch` mapowanie z EXPERIENCE („Odtwarzacz Netflixa (`watch`)”, tabela kontekstów, W1–W10): ↓ otwiera panel `selector-audio-subtitle` niezaufanym kliknięciem przycisku `control-audio-subtitle` (po obudzeniu schowanych kontrolek niezaufanym ruchem myszy w stronie), ring `focus-ring-injected-inset` chodzi po kolumnach, OK klika pozycję, Back zamyka panel niezaufanym `pointerleave`; PageRuntime dostaje wariant ringu, zamknięcie panelu przy `pause` (W8) i ciszę kursora na zdarzeniach niezaufanych. Lista zaufanych klawiszy AD-1 bez zmian (W2), pomiar `isTrusted` w Implementation Notes.

## Boundaries & Constraints

**Always:** tylko API `DriverApi` (AD-6); jedyny kanał do odtwarzacza poza zdarzeniami DOM w stronie to `trustedKey` z listy `Space`/`ArrowLeft`/`ArrowRight`; pierwszeństwo W6: nakładka > panel > przycisk pominięcia > zwykłe oglądanie; ring w panelu tylko wariant inset, poza panelem bez zmian; otwarcie panelu i ruch ringu nie przewijają dokumentu ani wideo (W9); fixture'y oczyszczone, przez `sanitize-fixture.mjs` i strażnika; każda zmiana kontraktu przez rekord Core i `npm run contracts` (AD-16).

**Never:** nowy klawisz w `BrowserHost.TrustedKeys.cs` ani `Input.*` z drivera; własne menu MediaStation nad panelem (W10); mapowanie innych kontrolek (W10); zmiana wyboru napisów lub dźwięku na prawdziwym koncie w żywych przebiegach (wybór idzie do odbioru, J5); `el.focus()` na pozycjach panelu; zmiana AD-1/AD-7.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| W1 otwarcie, kontrolki widoczne | ↓ przy zwykłym oglądaniu albo przy przycisku pominięcia | klik `control-audio-subtitle`, panel, ring inset na `subtitle-item-selected-*` (bez wyboru: pierwsza pozycja napisów), wideo bez zmiany, `actionResult panel` | panel nie pojawi się w 2 s: brak ringu, nic więcej |
| W1 kontrolki schowane | ↓, brak przycisku i brak `control-*` w DOM | `pointermove`+`mousemove` na `[data-uia="player"]`, potem tik klika przycisk i stawia ring; `actionResult panel` | przycisk nie pojawi się w 2 s: prośba wygasa |
| W1 tytuł bez przycisku | ↓, `control-*` są, `control-audio-subtitle` nie | nic, `none` | — |
| W2 | ↑ poza panelem i nakładką | nic, bez `trustedKey`, `none` | — |
| W3 ruch | ↑/↓ w kolumnie; ←/→ między kolumnami | sąsiednia pozycja bez zawijania; inna kolumna na jej obecnym wyborze; skrajna kolumna ← lub → nic; lista przewija się wewnątrz `ul`, pozycja cała widoczna; bez `trustedKey` | — |
| W4 wybór | OK z ringiem na pozycji | `click()` pozycji, panel zostaje, ring zostaje (po przerysowaniu wraca na `*-selected-*` tej kolumny), bez pauzy, `actionResult panel` | — |
| W5 Back w panelu | Back przy otwartym panelu | `pointerout`/`pointerleave`/`mouseout`/`mouseleave` na panelu, ring zdjęty (albo na przycisku pominięcia, jeśli widoczny), DOM-fokus wraca na `[data-uia="player"]`, `handled`, bez `history.back` | — |
| W6 nakładka | nakładka przy otwartym panelu | ring na głównej akcji nakładki, panel zamknięty, nie wraca; ↓ przy nakładce chodzi po jej przyciskach | — |
| W6 przycisk pominięcia | przycisk pojawia się przy otwartym panelu | ring zostaje w panelu, OK wybiera pozycję; po Back ring na przycisku | — |
| W7 | Netflix zamyka panel sam | ring zdjęty w tiku, klawisze według wiersza pod panelem | — |
| W8 | `pause` (Home, Alt+Tab, start innej aplikacji, adopcja, wybudzenie) przy otwartym panelu | panel zamknięty, ring zdjęty, wideo na pauzie; po powrocie OK wznawia | — |
| Ładowanie | `/watch` bez `watch-video` | wszystkie klawisze nic, Back `history.back` | — |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts` -- jedyne miejsce logiki: `onAction` gałąź `watch` (l. 581–619), `onBack` (743–767), `onTick` (729–738), `onScreen` (690–696, zejście z `watch`), `CHROME` (67) i `overlayButtons` (391). Wzorce do użycia: `withoutScroll` (405), `ringInPlace` (414), `syncPrompt`, `syncOverlay`, `dropOverlay`. Stan modułu jak `promptRing`/`overlaySeen`.
- `web/page/runtime/focus.ts` -- `FOCUS_RING` (11), `set` (116–137): dojdzie `FOCUS_RING_INSET` i parametr wariantu; `move`/`place` bez zmian.
- `web/page/runtime/driver.ts` -- kontrakt `ServiceDriver`: dojdzie opcjonalne `onPause?(api)`.
- `web/page/runtime/runtime.ts` -- `bridge.receive('pause')` (166–168): woła `driver?.onPause?.(api)` przed `pause.pause()`.
- `web/page/runtime/idle-cursor.ts` -- `moved`/`wake` (37–48): pomijają zdarzenia z `isTrusted === false`.
- `src/MediaStation.Core/Contracts/PageMessages.cs` -- `PageActionTarget` (~455–488): nowa wartość `Panel`; `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs` (l. 20–33) `InlineData("panel", PageActionTarget.Panel)`.
- `web/scripts/sanitize-fixture.mjs` + `web/page/drivers/netflix/fixture-guard.ts` (+ `sanitize-fixture.test.ts`, `fixture-guard.test.ts`) -- dozwolone `selector-audio-subtitle`, pozycje `(audio|subtitle)-item(-selected)?-(Off|\d{1,2})` (nazwa języka → numer), `ul` i `h3` w panelu, limit pozycji na kolumnę; komentarz `Zrzut oczyszczony: watch, …` już dozwolony.
- `web/page/drivers/netflix/fixtures/watch-audio-subtitle.html` (nowy) -- z surowego `panel-open.html` sondy (poza repo, `%LOCALAPPDATA%\MediaStation\logs\watch-panel-probe-20261110-084801`), przez sanitizer.
- `web/page/drivers/netflix/watch-panel.test.ts` (nowy) -- testy W1–W10 i wierszy tabeli kontekstów przez cały runtime, wzorem `watch-keys.test.ts` (`testWindow`, `startOn`, `press`, `layout`, licznik klików); istniejące `watch-keys.test.ts:293`, `watch-prompts.test.ts:379` (↓ „nic”) do zmiany na nowe zachowanie.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` (część c, l. 202–212), `tools/check-netflix-dpad/page-expressions.ps1` (`$WatchProbeTemplate` 266), `tools/check-watch-keys-prompt.ps1` (samotest symulowanego odtwarzacza), opis w `tools/check-netflix-dpad.ps1` -- krok 14c: ↓ otwiera panel, Back zamyka.
- `tools/netflix-watch-panel-probe.mjs` (nowy, już napisany) -- sonda pomiaru; nie kod produktu.
- Nie zmieniać: `BrowserHost.TrustedKeys.cs`, AD-1/AD-7, `WATCH_KEYS`, gałęzie poza `watch`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs`, `tests/.../BrowserHostTests.ActionResult.cs` -- `PageActionTarget.Panel` („otwarcie panelu dźwięku i napisów odtwarzacza albo klik jego pozycji”) i wiersz testu; `npm run contracts` -- AD-16.
- [x] `web/page/runtime/focus.ts` -- `FOCUS_RING_INSET = 'inset 0 0 0 5px #FFFFFF, inset 0 0 0 8px #0F1012'`, `set(element, rows?, ring: 'outset' | 'inset' = 'outset')`; ten sam element z innym wariantem przemalowuje; test w `focus.test.ts` (zgodność z DESIGN jak `FOCUS_RING`) -- W9.
- [x] `web/page/runtime/driver.ts`, `runtime.ts` -- `onPause?(api)` przed `pause.pause()`, wyjątek drivera nie blokuje `pauseResult`; test w `runtime.test.ts` -- W8.
- [x] `web/page/runtime/idle-cursor.ts` -- zdarzenie niezaufane nie budzi kursora; test w `idle-cursor.test.ts` -- budzenie kontrolek nie może pokazać kursora.
- [x] `web/page/drivers/netflix/driver.ts` -- panel według Design Notes; `actionResult` `panel`; `CHROME` obejmuje `selector-audio-subtitle`; `onPause` zamyka panel -- W1–W10.
- [x] `web/scripts/sanitize-fixture.mjs`, `fixture-guard.ts`, ich testy, `fixtures/watch-audio-subtitle.html` -- fixture panelu: obie kolumny, znaczniki wyboru, ≥ 8 pozycji w kolumnie napisów -- verify.
- [x] `web/page/drivers/netflix/watch-panel.test.ts`, `watch-keys.test.ts`, `watch-prompts.test.ts`, `watch-interrupt.test.ts`, `action-target.test.ts` -- po jednym teście na W1–W10 i wiersz tabeli kontekstów (macierz wyżej), aktualizacja starych asercji ↓ -- verify.
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `page-expressions.ps1`, `tools/check-watch-keys-prompt.ps1`, opis w `tools/check-netflix-dpad.ps1` -- 14c: ↑ bez zmian; ↓ na zatrzymanym: w 3 s panel otwarty, jeden ring inset na pozycji `subtitle-item-selected-*` (dowód: kolumna i `selected`, bez nazwy języka), `paused` i `t` bez zmian, 0 `trustedKeyDispatched`, `keydown` bez zmian, `pageActionResult {target: panel}`, zrzut `watch-panel.png`; Back: `pageBackResult {handled: true}`, w 3 s panel zamknięty, 0 ringów obu wariantów, bez nowego `pageScreen`, `paused` i `t` bez zmian. Samotest: symulowany odtwarzacz dostaje panel, przypadki zielone -- verify.

**Acceptance Criteria:**
- Given wpisy macierzy, when `npm test` w `web/`, then każdy wiersz ma test i wszystkie przechodzą, a stare testy `watch*` przechodzą z nowym ↓.
- Given `npm run contracts`, `npm run typecheck`, `npm test`, `dotnet test`, when uruchomione na gałęzi, then kod 0.
- Given żywe `tools/check-netflix-dpad.ps1` na UM760, when krok 14 dochodzi do części c, then panel otwiera się z ↓ i zamyka Back według asercji wyżej, a przebieg ma kod 0 (albo nie dotyczy z powodem kontroli), bez nowych problemów.
- Given pomiar tła panelu, when wybrany wariant ringu, then kontrast jednego z pasów do przyległego tła ≥ 3:1, zapisany w Implementation Notes.

## Design Notes

Selektory z pomiaru: `PANEL = '[data-uia="selector-audio-subtitle"]'`, `PANEL_BUTTON = '[data-uia="control-audio-subtitle"]'`, kolumny w kolejności dokumentu: `li[data-uia^="audio-item-"]`, `li[data-uia^="subtitle-item-"]`, wybór `[data-uia^="audio-item-selected-"]` / `[data-uia^="subtitle-item-selected-"]`, przewijany kontener pozycji = `item.closest('ul')`.

Gałąź `watch` w `onAction`, po widoku odtwarzacza: (1) nakładka → zamknij panel, dalej jak dziś; (2) panel otwarty → klawisze panelu (`'ring'`/`'none'` dla ruchu, `'panel'` dla OK; ring poza panelem najpierw tylko staje na wyborze napisów, `'ring'`); (3) ↓ → otwarcie (W1); (4) reszta jak dziś. Otwarcie: z widocznym przyciskiem `click()` od razu; bez żadnego `control-*` niezaufane `pointermove` i `mousemove` w środku `[data-uia="player"]` i prośba ważna 2 s; z `control-*` bez przycisku nic. `onTick` na `watch`: prośba + przycisk → `click()`; panel bez ringu w nim i prośba albo świeże otwarcie → ring na wyborze napisów; ring na pozycji odłączonej od DOM (przerysowanie po OK) → ring na `*-selected-*` tej samej kolumny; panel zniknął (W7) → ring zdjęty. Ring: `withoutScroll([item], () => focus.set(item, undefined, 'inset'))`, potem przewinięcie samego `ul` o różnicę prostokątów (pozycja cała widoczna). Zamknięcie: zdarzenia leave na panelu, zdjęcie ringu, `player.focus({ preventScroll: true })`, gdy `document.activeElement` to `body` albo jest odłączony.

W6 w tiku: nakładka sprawdzana pierwsza (zamyka panel i bierze ring); przy otwartym panelu `syncPrompt` nie przestawia ringu (przycisk pominięcia nie zabiera go z panelu), a `promptRing` jest wtedy zapamiętywany bez `set`; po zamknięciu panelu (Back) `syncPrompt` od razu stawia ring na przycisku, jeśli widoczny.

Pomiar (Implementation Notes) pokazał, że DOM-fokus po otwarciu przechodzi na panel, a po zamknięciu na `body`; zaufany `Space` po zamknięciu sprawdza żywa kontrola (część d/e po c).

## Verification

**Commands:**
- `cd web && npm ci && npm run contracts && npm run typecheck && npm test` -- expected: exit 0.
- `dotnet test` -- expected: 0 failed.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1` i `pwsh -NoProfile -File tools/check-watch-keys-prompt.ps1`; `tools/check-dpad-verdict.ps1` w obu -- expected: exit 0 (kontrole scalenia 3 i 4).
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (raz, bez `-EpisodePrompts`) -- expected: exit 0; krok 14c z rekordami panelu i zrzutem `watch-panel.png`.

**Manual checks (if no CLI):**
- Przed i po przebiegu: brak MediaStation, brak Edge z portem debugowania (9224, 9238, 9433, 9434), `foreground.lock` wolny; obserwacje D-pada (DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156) jako `Update` w `deferred-work.md`.

## Implementation Notes

- Ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), 2026-11-10, worktree `ancient-elm`, gałąź `ticket/12.9-pilotem-dochodze-na-odtwarzaczu-netflixa-do`. Przed pracą: 0 procesów MediaStation, brak Edge z `--remote-debugging-port` (9224, 9238, 9433 wolne; bez osieroconego kiosku profilu `netflix`), `foreground.lock` brak, zadanie `MediaStation-PauseMeasure` niezarejestrowane.
- Dlaczego full: szacunek > 100 linii (driver ~150, testy ~400, sanitizer/strażnik, krok 14 i samotest), 10+ plików poza mechaniką.

### Pomiar panelu (sonda `tools/netflix-watch-panel-probe.mjs`, Edge 157.0.4341.42, kopia profilu `netflix`, port 9434)

Dowody poza repo (zrzuty i nazwy języków to dane konta): `%LOCALAPPDATA%\MediaStation\logs\watch-panel-probe-20261110-084801` (przebieg 1) i `-085110` (przebieg 2). Sonda wysyła przez CDP tylko `Runtime.evaluate`, `Page.navigate`, `Page.enable`, `Page.captureScreenshot` (blokuje `Runtime.enable` i każde `Input.*`), więc każde zdarzenie w stronie ma `isTrusted: false`; nasłuch capture na `window` zapisywał `isTrusted` każdego zdarzenia.

| Co wysłano (niezaufane) | Co zrobiła strona | `isTrusted` |
|---|---|---|
| `control-audio-subtitle.click()` przy grającym wideo | panel `selector-audio-subtitle` z dwiema kolumnami w 1,5 s; wideo gra dalej (t 0,13 → 1,84 s, `paused: false`); pasek czasu (`timeline*`) znika; DOM-fokus na panel | `click` false; `focusin` panelu true (fokus daje kod Netflixa) |
| ten sam `click()` przy zatrzymanym | panel jak wyżej, wideo dalej zatrzymane | jw. |
| kontrolki schowane (bez `control-*` w DOM 1,8 s po pauzie), `pointermove`+`mousemove` w środku `[data-uia="player"]` | kontrolki z przyciskiem wracają w ≤ 1,5 s; `click()` otwiera panel; przy otwartym panelu kontrolki i panel zostają 8 s bez zdarzeń | false |
| `keydown`/`keyup` `Escape` na aktywnym (panelu) | nic, panel otwarty | false |
| drugi `click()` przycisku | nic, panel otwarty | false |
| `pointerout`, `pointerleave`, `mouseout`, `mouseleave` na panelu | panel zamknięty w 1,2 s; DOM-fokus na `body` | false; `focusout` true |

Handlery React (`__reactProps`): przycisk `onClick`, `onPointerEnter/Leave`, `onKeyDown`, `onFocus`, `onBlur`; pozycja `li` `onClick`, `onKeyDown`; panel `onClick`, `onKeyDown`; przodek panelu `onPointerEnter/Leave`. Żaden z tych handlerów nie czyta `isTrusted` w swoim źródle (płytki odczyt: nie widać funkcji, które wołają). Wniosek (auto, 2026-11-10): znane ryzyko z Notes epiki nie zachodzi dla otwarcia ani zamknięcia, więc bez `blocked` i bez zmiany AD-1/AD-7. Wybór pozycji niezaufanym `click()` (W4) nie był wykonany na żywo, bo brief zabrania zmiany wyboru na koncie; zostaje do odbioru (J5) z tym zastrzeżeniem.

DOM: `div[selector-audio-subtitle]` (`tabindex=0`, `overflow: hidden`, tło `rgb(38, 38, 38)`) → dwie kolumny `div` → `h3` + `ul` (`overflow-y: scroll`, 697 px; dźwięk 20 pozycji, scrollHeight 1223; napisy 38, scrollHeight 2460) → `li[data-uia]` (`tabindex=0`, 62 px, przezroczyste, promień 0, lewa krawędź `li` = lewa krawędź `ul`). Nazwa pozycji to `audio-item-<język>` / `subtitle-item-<język>`, wybrana `…-item-selected-<język>` ze znacznikiem `svg[data-uia="audio-selected"]`; napisy mają `subtitle-item-Off`. `scrollIntoView` ostatniej pozycji (`nearest` i `center`) przewija tylko `ul`; `scrollTop` dokumentu 0, `y` wideo i odtwarzacza 0.

Ring (W9): zrzut `ring-outset.png` — zewnętrzny pierścień przycięty przez `ul` (widać tylko pasy góra/dół), `ring-inset.png` — wariant inset widać z czterech stron. Wybór: `focus-ring-injected-inset`. Kontrast (WCAG, liczony z wartości): biały `#FFFFFF` vs tło panelu `#262626` 15,13:1 (styka się z tłem poza pozycją, bo pozycja jest przezroczysta), ciemny `#0F1012` vs `#262626` 1,26:1, biały vs ciemny 19,04:1; jeden z pasów ≥ 3:1 na każdym tle — spełnione.

Konto: sonda gra tylko tytuł pierwszej karty `progress-card` i od razu pauzuje. W przebiegu 1 tytuł ruszył od 0,13 s (w przebiegu 12.8 ta karta stała na ~11 s), a seek wrócił do 0,13 s, więc pozycja tej karty przesunęła się o ~11 s do początku odcinka; przebieg 2 zaczął od 0,69 s i wrócił na 0. Zapis w `deferred-work.md` (DW-168, `Update`).

### Implementacja i decyzje (auto, 2026-11-10)

- Driver: stan modułu `panelOpening` (prośba ↓: budzenie albo klik, wygasa po 2 s), `panelClosing` (panel, który driver zamyka, nie liczy się jako otwarty, dopóki nie zniknie z DOM, najwyżej 2 s; klawisz w trakcie zamykania nie stawia na nim ringu z powrotem), `panelRing` (pozycja i kolumna ringu). Drugi ↓ w trakcie otwierania to `none` bez drugiego kliku przycisku. Ring zgubiony przy przerysowaniu po OK: tik stawia go na `*-selected-*` tej kolumny; strzałka przed tikiem rusza od tego wyboru, a OK tylko przywraca ring (`ring`), jak w rzędach karuzeli.
- Zdarzenia budzenia i zamknięcia bez `view` w inicjalizacji: jsdom odrzuca okno innego realmu, a React bierze okno z celu zdarzenia; pomiar wysyłał je z `view`, żywy przebieg niżej pokazał, że zamknięcie działa i bez niego.
- `onPause` w runtime: wyjątek drivera idzie tylko do konsoli strony jako nazwa błędu (`[MediaStation] onPause: <name>`), `pauseResult` wychodzi zawsze.
- Kontrakt: `PageActionTarget.Panel` przed `Other`.
- Sanitizer: limit `MAX_PANEL_ITEMS = 12` pozycji na kolumnę poza wybraną (wybrana zostaje zawsze); numer per kolumna w kolejności dokumentu, `Off` bez numeru; `ul` i `h3` tylko wewnątrz panelu; `div` kolumn odpada (driver ich nie czyta). Fixture `watch-audio-subtitle.html` z przebiegu 1: 13 pozycji dźwięku i 13 napisów, oba znaczniki `-selected-`, przycisk `control-audio-subtitle` w `controls-standard`.
- Kontrola (poza listą planu, dla bezpieczeństwa konta): strażnik kroku 14 (`$WatchPromptGuardTemplate`) zatrzymuje w capture każdy klik w pozycję panelu i liczy go w `panelStopped` (problem, gdy ≠ 0); panel nadal otwarty po Back kończy krok wyjątkiem przed OK części d. `$WatchDomTemplate` ma `PANEL` w `CHROME`, pole `panel`, a ring z panelu zapisuje jako `subtitle-item-selected-*` (bez języka).

### Weryfikacja (ran on UM760, `MEDIASTATION` / `F7BSI` / `EliteMini Series`, 2026-11-10)

- `npm ci`, `npm run contracts`, `npm run typecheck`: kod 0. `npm test`: 48 plików, 1851 testów, 0 błędów (nowy `watch-panel.test.ts`: 29 testów, po wierszu macierzy W1–W10 i tabeli kontekstów; zmienione stare asercje ↓ w `watch-keys.test.ts`, `watch-prompts.test.ts`, `bundle.dom.test.ts`; `action-target.test.ts` z `panel`; `check-watch-prompt.test.ts` z `panelStopped`).
- `dotnet test`: 2908 testów, 0 błędów.
- `tools/check-watch-keys-prompt.ps1` w Windows PowerShell i `pwsh`: 10 przypadków PASS, kod 0 (nowe: `panel-not-opened`, `panel-stays-open`, `panel-ring-off`; `-BreakCase panel-stays-open` daje kod 1). `tools/check-dpad-verdict.ps1` w obu: kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`, potem `tools/check-netflix-dpad.ps1` raz, bez `-EpisodePrompts`: `VERDICT PASS`, kod 0, 0 problemów; dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261110-092133`. Krok 14c: ↓ na zatrzymanym `t` 11 s → `panel: true`, `insetRings` 1, `panelRing {column: subtitle, selected: true}`, `rings` 0, `paused` i `t` bez zmian, `keydown` 3 → 3, 0 `trustedKeyDispatched`, `targets [panel]`, zrzut `watch-panel.png`; Back → `handled [true]`, `delivered` 1, `screens` 0, w 3 s `panel: false` i 0 ringów obu wariantów, `paused` i `t` bez zmian, `panelStopped` 0. Części d–f po zamknięciu panelu zielone (OK wznowił przez `play()`, strzałki i przytrzymanie dały zaufane klawisze).
- Przed i po przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, porty 9224, 9238, 9433, 9434 wolne, `foreground.lock` brak.
- Obserwacja do odbioru (J5): na `watch-panel.png` panel ma też własną białą ramkę Netflixa (DOM-fokus na panelu, `data-focus-visible-added`) obok ringu inset na pozycji; czy to „jeden fokus” według W9 i Accessibility Floor, ocenia odbiór. Wybór pozycji (W4) na żywo dalej niewykonany (zakaz zmiany wyboru na koncie), więc zostaje do odbioru.

### Po przeglądzie (ran on UM760, `MEDIASTATION` / `F7BSI` / `EliteMini Series`, 2026-11-10)

- Łatki przeglądu (wiersze `[patch]` w Review Triage Log): driver — termin odprawy panelu po `pause` w trakcie otwierania (`panelDismissUntil`), kasowanie oczekującego otwarcia innym klawiszem, powrót DOM-fokusu na `player` w W7; testy `watch-panel.test.ts` (32) i nowy `check-watch-panel.test.ts` (szablony kroku 14 na fixture'ze panelu, bez nazwy języka); krok 14c czeka na schowane kontrolki, 5 s na panel, przejście W3, zatrzymanie przed Back bez panelu, nieczytelny stan strażnika to problem; samotest z `panel-click-stopped` (11 przypadków); sonda: blokada, `not playing`, numer kolejny zdarzeń.
- `npm run contracts`, `npm run typecheck`: kod 0; `npm test`: 49 plików, 1856 testów, 0 błędów. `dotnet test`: 2908, 0 błędów. `tools/check-watch-keys-prompt.ps1` i `tools/check-dpad-verdict.ps1` w Windows PowerShell 5.1 i `pwsh`: kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`: kod 0; `tools/check-netflix-dpad.ps1` raz, bez `-EpisodePrompts`: kod 0, `VERDICT PASS`, `problems []`, `excluded []`; dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261110-095720`. Krok 14c: `controlsHidden: true` (↓ przy schowanych kontrolkach, budzenie niezaufanym ruchem myszy przez produkt), panel z ringiem inset na `{subtitle, selected: true}`, `targets [panel]`, `paused` i `t` (17,334 s) bez zmian, `keydown` 3 → 3; przejście `watch-keys-panel-walk`: ↓ `{subtitle, false}`, ↑ `{subtitle, true}`, ← `{audio, true}`, → `{subtitle, true}`, zawsze 1 ring inset i 0 zewnętrznych; Back `handled [true]`, `screens` 0, panel zamknięty, 0 ringów, `panelStopped` 0. Części d–f po zamknięciu zielone.
- Obserwacje D-pada z Notes epiki w obu przebiegach (`-092133`, `-095720`): DW-156 nie wrócił (bez `[14] watch-keys-paused-left`, wykluczenie niepotrzebne), DW-126 i DW-150 bez `saw keydown`, DW-146 i DW-147 bez przycisku w kroku 14 (21 i 29 odczytów `watch-keys-dom`, `prompts []`), DW-151 i DW-154 bez `ring-gap`, DW-152 bez `moved N titles`; `Update` w `deferred-work.md`.
- Przed i po każdym przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, `foreground.lock` brak. Konfiguracji kafelka `netflix` nie ruszano.

## Plan Change Log

- 2026-11-10 (auto): poza Code Map zmienione `web/page/runtime/bundle.dom.test.ts` (↓ na `watch` klika przycisk panelu) i `web/page/drivers/netflix/check-watch-prompt.test.ts` (stan strażnika z `panelStopped`); strażnik kroku 14 zatrzymuje kliki w pozycje panelu (bezpieczeństwo konta w żywych przebiegach).

## Review Triage Log

### 2026-11-10 — Review pass
- verdicts: 38 findings — high 0, medium 11, low 22, false 3, maybe-false 2
- findings:
  - `[medium]` `[patch]` (blind 1) Ścieżka schowanych kontrolek (budzenie bez `view`) nie biegła na żywo; 14c naciska ↓ przy kontrolkach w DOM — prawda (dowód 14c: kontrolki po zaufanych strzałkach). Łatka: 14c czeka do 10 s na schowanie kontrolek przed ↓ i zapisuje `controlsHidden`; nowy żywy przebieg.
  - `[low]` `[patch]` (blind 2) Okno 3 s w 14c krótsze niż 2 s + 2 s drivera — prawda; łatka: 5 s na panel.
  - `[medium]` `[patch]` (blind 3) `pause` po kliku przycisku, przed narysowaniem panelu, zostawia panel bez ringu po powrocie (W8) — prawda (`onPause` zeruje tylko `panelOpening`); łatka: termin odprawy, `syncPanel` zamyka panel, który pojawi się przed nim; dwa testy W8.
  - `[low]` `[reject]` (blind 4) Gdy zdarzenia leave nie zamkną panelu, po 2 s znów liczy się jako otwarty — możliwe tylko przy zmianie Netflixa (pomiar i żywe 14c: zamyka); przejście awaryjne to nowa gałąź, a żywa kontrola wyłapie taką zmianę.
  - `[low]` `[reject]` (blind 5) Wygasła prośba ↓ daje w logu `panel` bez śladu porażki — rzadkie (przycisk wraca w ≤ 1,5 s), naprawa to nowa powierzchnia logu.
  - `[medium]` `[patch]` (blind 6) Samotest zawsze zwraca `panelStopped = 0` — prawda (ta sama przyczyna co verification-gap 1); łatka: pole w symulatorze, przypadek `panel-click-stopped`.
  - `[low]` `[patch]` (blind 7) Nieczytelny stan strażnika daje `panelStopped = 0`, inny prefiks problemu — prawda; łatka: problem przy nieczytelnym stanie, prefiks `watch-keys-panel-back:`. Część „klik w d–f nieliczony”: panel jest wtedy zamknięty (asercja 14c), więc nie ma pozycji do kliknięcia.
  - `[low]` `[reject]` (blind 8) Kontrola nie czyta powrotu DOM-fokusu na odtwarzacz — skutek (zaufane klawisze działają po zamknięciu) sprawdzają części d–f; test jsdom W5 sprawdza fokus.
  - `[low]` `[patch]` (blind 9) Sonda: nieczytelny `foreground.lock` = wolny — prawda; łatka: nieczytelny = zajęty (odmowa), jak `netflix-dump-screens.mjs`.
  - `[low]` `[patch]` (blind 10) Sonda ignoruje wynik czekania na odtwarzanie przed `t0` — prawda; łatka: `NotApplicable('not playing')`.
  - `[low]` `[patch]` (blind 11) `takeEvents` indeksem w logu przycinanym `shift()` — prawda po 600 zdarzeniach; łatka: numer kolejny.
  - `[medium]` `[defer]` (blind 12) Decyzja o `isTrusted` i zastrzeżenie W4 bez wpisu w Notes epiki i notatki dla `fp-acceptance` — prawda; brief zabrania zmian epiki, więc do Build leada (`deferred`, handoff Open).
  - `[low]` `[reject]` (blind 13) Plan odhacza `watch-interrupt.test.ts`, którego diff nie zmienia — prawda, ale naprawa to edycja planu tej budowy.
  - `[low]` `[reject]` (blind 14) `check-watch-prompt.test.ts` sprząta stan drivera tylko na końcu testu — wycieka tylko po już czerwonym teście.
  - `[low]` `[reject]` (blind 15) Wyjątek `onPause` tylko w konsoli strony, zbędne linie — driver nie ma znanej ścieżki wyjątku, a `pauseResult` wychodzi zawsze; kosmetyka.
  - `[medium]` `[patch]` (edge 1) Prośba ↓ przy schowanych kontrolkach przeżywa OK/←/→, a tik otwiera potem panel — prawda (`panelOpening` zostaje); łatka: inny klawisz bez otwartego panelu kasuje prośbę; test.
  - `[low]` `[reject]` (edge 2) ↓ zaraz po Back, gdy zamykany panel jest jeszcze w DOM, przepada — użytkownik naciska jeszcze raz; naprawa to nowa gałąź ponowienia.
  - `[low]` `[patch]` (edge 3) Gdy Netflix sam zamknie panel (W7), DOM-fokus zostaje na `body` — prawda; łatka: `restorePlayerFocus` w gałęzi W7; test W7.
  - `[low]` `[reject]` (edge 4) Przycisk pominięcia przy otwartym panelu w 14c: strzałki drogi powrotnej idą do panelu — panel jest otwarty kilka sekund na zatrzymanym wideo; mało prawdopodobne, naprawa to nowa gałąź.
  - `[low]` `[reject]` (edge 5) Panel otwarty po Back: wyjątek bez drogi powrotnej — przebieg kończy się `run aborted`, a `finally` zamyka aplikację i przeglądarkę, więc odtwarzacz i tak schodzi; pozycja zmienia się o ≤ 10 s jak w każdym kroku 14.
  - `[low]` `[patch]` (edge 6) = blind 10.
  - `[low]` `[patch]` (edge 7) = blind 9.
  - `[medium]` `[patch]` (verification-gap 1) Brak przypadku samotestu z `panelStopped` ≥ 1 — luka z dowodem soczewki; grupa blind 6.
  - `[medium]` `[patch]` (verification-gap 2) Nowe pola `$WatchProbeTemplate` i `$WatchDomTemplate` (w tym zdjęcie nazwy języka) sprawdzane tylko na żywo — luka; łatka: vitest szablonów na fixture'ze panelu z nazwą języka.
  - `[medium]` `[patch]` (verification-gap 3) W8 w trakcie otwierania bez testu — luka; grupa blind 3.
  - `[medium]` `[patch]` (verification-gap, inne 1) = blind 3.
  - `[medium]` `[patch]` (verification-gap, inne 2) `Test-WatchPanel` wysyła Back także bez otwartego panelu: `history.back` opuszcza odtwarzacz, a d–f naciskają OK poza nim na prawdziwym koncie — prawda; łatka: wyjątek przed Back, samotest `panel-not-opened` oczekuje zatrzymania.
  - `[maybe-false]` `[defer]` (intent 1) Wybór W4 przyjmowany z niezaufanego kliku wywnioskowany, nie zmierzony — `verify` oddaje wybór do odbioru (J5); gdyby fałsz, `medium`; rozstrzygnie J5 krok 3.
  - `[maybe-false]` `[reject]` (intent 2) OK na wybranej pozycji klika ją bez warunku — klik wybranej pozycji to ten sam wybór; gdyby Netflix coś zmieniał, tylko `low`; rozstrzygnąłby klik na żywo, którego brief zabrania.
  - `[low]` `[reject]` (intent 3) 14c otwiera panel tylko na zatrzymanym wideo, J5 zaczyna od grającego — sonda zmierzyła otwarcie przy grającym (gra dalej), a ścieżka drivera nie zależy od `paused` (test jsdom z grającym).
  - `[medium]` `[patch]` (intent 4) Budzenie schowanych kontrolek nie biegło na żywo przez produkt — grupa blind 1.
  - `[low]` `[patch]` (intent 5) W3 bez żywego dowodu — prawda; łatka: w 14c ↓, ↑, ←, → w panelu bez OK, asercje `panelRing` i rekord `watch-keys-panel-walk`.
  - `[false]` `[reject]` (intent 6) Fixture bez `div` kolumn i `svg` — `verify` żąda dwóch kolumn (dwa `ul`), znacznika wyboru (`-selected-` w `data-uia`) i przewijanej listy (`ul`); driver nie czyta ani `div`, ani `svg`.
  - `[false]` `[reject]` (intent 7) W6/W7 tylko w jsdom — `verify` żąda dla nich właśnie Vitest.
  - `[low]` `[reject]` (intent 8) W8: ścieżki hosta (Home, Alt+Tab, adopcja, wybudzenie) nieodtworzone — wszystkie wysyłają `pause` (AD-5, testy hosta poza tą zmianą); strona dostaje ten sam komunikat.
  - `[low]` `[defer]` (intent 9) Biała ramka Netflixa wokół panelu — DW-177, odbiór.
  - `[false]` `[reject]` (intent 10) Bramka „bez nowych problemów” liczona po zmianie kroku 14 — zmiana ↓ jest celem ticketu, więc stara asercja „↓ nic” musiała się zmienić; reszta kroków bez zmian, a nowe asercje są ostrzejsze.
  - `[low]` `[defer]` (intent 11) Sonda przesunęła pozycję karty o ~11 s — DW-168 (decyzja użytkownika „zostaw”).

## Auto Run Result

**Status:** built (2026-11-10, ran on UM760: `MEDIASTATION` / `F7BSI` / `EliteMini Series`).

**Wynik.** Na `watch` ↓ otwiera panel dźwięku i napisów Netflixa (`selector-audio-subtitle`) niezaufanym `click()` przycisku `control-audio-subtitle`, a przy schowanych kontrolkach najpierw budzi je niezaufanym `pointermove`/`mousemove` na odtwarzaczu; ring `focus-ring-injected-inset` staje na wybranych napisach, ↑/↓ i ←/→ chodzą po pozycjach i kolumnach, OK klika pozycję, Back zamyka panel niezaufanym `pointerleave` i zostaje na `watch`; nakładka zamyka panel, przycisk pominięcia nie zabiera ringu, `pause` zamyka panel (W1–W10). Lista zaufanych klawiszy AD-1 bez zmian. Pomiar `isTrusted` (sonda `tools/netflix-watch-panel-probe.mjs`): otwarcie i zamknięcie działają z niezaufanych zdarzeń, handlery nie czytają `isTrusted`, więc bez `blocked`; wybór pozycji (W4) na koncie nie był wykonany na żywo i idzie do odbioru (J5). Tło panelu `rgb(38, 38, 38)`, wariant inset (zewnętrzny przycina `ul`), biały pas vs tło 15,13:1.

**Pliki:**
- `web/page/drivers/netflix/driver.ts` -- panel na `watch` (otwarcie, ruch, wybór, zamknięcie, W6–W8), `onPause`.
- `web/page/runtime/focus.ts` -- `FOCUS_RING_INSET` i wariant ringu w `set`.
- `web/page/runtime/driver.ts`, `runtime.ts` -- `onPause?` przed zatrzymaniem wideo, wyjątek nie blokuje `pauseResult`.
- `web/page/runtime/idle-cursor.ts` -- zdarzenia niezaufane nie budzą kursora.
- `src/MediaStation.Core/Contracts/PageMessages.cs`, `tests/MediaStation.Core.Tests/BrowserHostTests.ActionResult.cs` -- `PageActionTarget.Panel`.
- `web/scripts/sanitize-fixture.mjs`, `web/page/drivers/netflix/fixture-guard.ts` (+ testy) -- panel w liście dozwolonej, język → numer.
- `web/page/drivers/netflix/fixtures/watch-audio-subtitle.html` -- nowy fixture panelu.
- `web/page/drivers/netflix/watch-panel.test.ts`, `check-watch-panel.test.ts` (nowe), `watch-keys.test.ts`, `watch-prompts.test.ts`, `action-target.test.ts`, `check-watch-prompt.test.ts`, `web/page/runtime/*.test.ts` -- W1–W10, wiersze tabeli kontekstów, szablony kroku 14.
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `page-expressions.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-watch-keys-prompt.ps1` -- krok 14c: ↓ otwiera panel (także przy schowanych kontrolkach), przejście W3, Back zamyka; strażnik zatrzymuje klik w pozycję panelu.
- `tools/netflix-watch-panel-probe.mjs` (nowy) -- sonda pomiaru panelu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- `Update` w DW-126, DW-146, DW-147, DW-150, DW-151, DW-152, DW-154, DW-156, DW-159, DW-168; nowe DW-176 (architektura: `panel`, `onPause`), DW-177 (UX: ramka Netflixa, tło panelu w DESIGN).

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment):** 38 uwag — high 0, medium 11, low 22, false 3, maybe-false 2. Łatki: 6 wpisów medium (budzenie schowanych kontrolek na żywo w 14c; W8 w trakcie otwierania; samotest `panelStopped`; kasowanie oczekującego otwarcia; testy szablonów kroku 14; zatrzymanie 14c bez otwartego panelu) i 6 low (okno 5 s, nieczytelny stan strażnika i prefiks, fokus w W7, przejście W3 na żywo, trzy poprawki sondy). Odłożone: 4 (Notes epiki i notatka `fp-acceptance` dla Build leada; W4 na żywo, `medium (unverified)`, do J5; ramka Netflixa, DW-177; pozycja karty, DW-168). Odrzucone: blind 4 (zamknięcie leave nie działa — tylko przy zmianie Netflixa, żywa kontrola to wyłapie), blind 5 (brak śladu wygasłej prośby — nowa powierzchnia logu), blind 8 (fokus po Back — skutek sprawdzają części d–f), blind 13 (naprawa to edycja planu), blind 14 (wyciek stanu tylko po czerwonym teście), blind 15 (kosmetyka `onPause`), edge 2 (↓ w trakcie zamykania — użytkownik ponawia), edge 4 (przycisk pominięcia przy panelu w 14c — mało prawdopodobne), edge 5 (`finally` i tak schodzi z odtwarzacza), intent 2 (OK na wybranej pozycji), intent 3 (14c na zatrzymanym — ścieżka nie zależy od `paused`), intent 6, 7, 10 (`false`), intent 8 (host wysyła `pause` we wszystkich ścieżkach W8).

**Follow-up review:** `true` — poprawiono 6 wpisów medium (≥ 2). Nieprzejrzane drugi raz ryzyko: termin odprawy panelu po `pause` liczony od chwili `pause` (2 s), a nie od kliku przycisku, więc panel narysowany później niż 2 s po wyjściu zostałby otwarty (W8), oraz nowe gałęzie kroku 14c (czekanie na schowane kontrolki, przejście W3, wyjątek przed Back) w samoteście opartym na symulatorze. Łatki według werdyktu: medium 6, low 6, high 0.

**Weryfikacja:** `npm run contracts`, `npm run typecheck`, `npm test` (49 plików / 1856) kod 0; `dotnet test` 2908/0; samotesty kroku 14 i werdyktu w PS 5.1 i pwsh kod 0; `dotnet publish` kod 0; `tools/check-netflix-dpad.ps1` dwa razy na UM760 (`-092133` przed łatkami, `-095720` po nich), oba kod 0, `VERDICT PASS`, `problems []`, `excluded []`; zrzut `watch-panel.png` (ring inset na wybranych napisach, widoczny z czterech stron). Kontrole scalenia: 1 `dotnet test` zielony; 2 `web/` zielone; 3 kontrola D-pada (zmienione jej pliki) z samotestami i `npm test` zielona; 4 samotesty `tools/*.ps1` w PS 5.1 i pwsh zielone.

**Ryzyka rezydualne:** wybór pozycji (W4) z niezaufanego kliku niezmierzony na żywo (J5; gdyby Netflix go odrzucał — poprawka AD-1/AD-7); biała ramka Netflixa wokół panelu obok ringu (DW-177, odbiór); architektura bez `panel` i `onPause` (DW-176); zamknięcie panelu przy wyjściu w tle zależy od tego, czy Netflix przetworzy zdarzenia leave w ukrytym oknie (test jsdom; W8 do odbioru).

## Independent review

2026-11-10 (auto), sesja „Review 12.9”, ran on UM760 (`MEDIASTATION` / `F7BSI` / `EliteMini Series`), worktree `ancient-elm`, gałąź `ticket/12.9-pilotem-dochodze-na-odtwarzaczu-netflixa-do`, diff `c5dd506...9718fc7`. `bmad-review`, pełny przegląd: soczewki adversarial (15 uwag), edge-case-hunter (13) i verification-gap (4); structure i prose nie dotyczą (diff kodu). Sekcje przeglądu budowy (Review Triage Log, Auto Run Result) nie były dowodem. Nakładanie się soczewek zaznaczone przy uwadze.

### Triage

- `[patch]` (adv 1) `onPause` woła `closePanel`, które zeruje `panelOpening`, zanim sprawdzi otwarcie w drodze, więc przy panelu w DOM (stary jeszcze się zamyka, ↓ kliknął nowy) odprawa nigdy się nie uzbraja (W8). Łatka: `giveUpOpening()` przed `closePanel`; test „`pause` while the old panel is still closing…”.
- `[patch]` (adv 2 = edge 1 = vg 4; also_consider brief) Termin odprawy 2 s od `pause`: ukryte okno dławi tik i rysuje późno, więc panel narysowany po terminie zostaje otwarty bez ringu. Łatka: `panelDismiss` bez terminu, kasuje go dopiero następne ↓ (`requestPanel`), zejście z `watch` (`resetPanel`) albo zamknięty nim panel; test z panelem 3 s po `pause`.
- `[patch]` (adv 3 = edge 2) Inny klawisz po kliku przycisku, przed narysowaniem panelu, kasował otwarcie, a panel i tak przychodził, bez ringu. Łatka: `giveUpOpening()` uzbraja odprawę dla klikniętego otwarcia; test ↓, OK, panel zamknięty, następne ↓ znów otwiera z ringiem.
- `[patch]` (adv 4) Otwarcie przez budzenie klikało przycisk, gdy w trakcie budzenia pokazała się nakładka (W6). Łatka: w `syncPanel` nakładka kasuje oczekujące budzenie; test.
- `[defer]` (adv 5) Schowane kontrolki i tytuł bez przycisku: ↓ budzi pasek Netflixa i daje `panel` (W1 „nic”). DW-178 (odbiór, nowa gałąź i powierzchnia logu).
- `[reject]` (adv 6) `openPanel` bez testu widoczności — pomiar i oba żywe 14c: Netflix wyjmuje panel z DOM (1,2 s), a driver czeka na `!isConnected`; zamontowany ukryty panel to hipotetyczna zmiana Netflixa, którą żywe 14c wyłapie (`panel` w sondzie), a jsdom nie ma układu, więc bramka widoczności wymagałaby zastępczego układu we wszystkich testach panelu.
- `[patch]` (adv 7 = edge 8) Przejście W3 zakładało pozycję pod wybranymi napisami: wybór na końcu kolumny (np. po J5) dawałby fałszywą czerwień zależną od konta. Łatka: `panelRing.last` w `$WatchProbeTemplate` (tylko boolean), przejście idzie wtedy ↑ i ↓; samotest `panel-selected-last`, vitest `last`. Część „kolumna dźwięku bez `-selected-`” `[reject]`: Netflix zawsze ma wybrany dźwięk (pomiar), a kontrola nazwałaby taki przypadek wprost.
- `[patch]` (adv 8 = vg 3) `controlsHidden` liczony z „żadna kontrolka nie jest pokazana”, a driver budzi tylko bez `control-*` w DOM, więc dowód ścieżki budzenia mógł być fałszywy. Łatka: pole `controlsInDom` w `$WatchDomTemplate` (test drivera), 14c czeka na `controlsInDom: false`; samotest `controls-in-dom`, vitest `controlsInDom`.
- `[defer]` (adv 9) `throw` w 14c przerywa cały przebieg (`run aborted`), więc kroku nie da się wykluczyć z nazwy. DW-179.
- `[patch]` częściowo (adv 10 = edge 9) Gałęzie 14c tylko w symulatorze: dodane przypadki `panel-guard-unreadable` (vg 2), `panel-closed-in-walk` (edge 7), `panel-selected-last`, `controls-in-dom`; samotest ma 15 przypadków, trzy nowe padają na kroku 14 z `9718fc7`, `panel-guard-unreadable` pilnuje istniejącej gałęzi. Reszta (`handled: false`, zaufany klawisz i `keydown` w przejściu) `[reject]`: to pojedyncze porównania wartości z rekordu tym samym wzorcem co sprawdzone przypadki.
- `[defer]` (adv 11) `PageActionTarget.Panel` i `onPause` rozszerzają zamknięte listy AD-7/AD-6 bez zmiany dokumentu, a linia „Never” planu mówi „zmiana AD-1/AD-7”. `Update` w DW-176; czy to poprawka AD-7 w rozumieniu Known risk, decyduje Build lead (handoff, Open). Przegląd nie zmienia AD.
- `[patch]` (adv 12) Sonda na bramce profilu klikała pierwszy kafelek (może cudzy albo dziecięcy profil). Łatka: `NotApplicable('profile gate')`, sonda nigdy nie wybiera profilu; `node --check` zielony, sondy nie uruchamiano (brief).
- `[patch]` częściowo (adv 13 = edge 10, edge 11 claim) Sonda: przy błędzie przed `t0` tytuł grał dalej — łatka: pauza w `finally` także bez `t0`; nagłówek sondy poprawiony (gra przy próbach otwarcia, poza odczytem gra, pauzuje i przewija przez `Runtime.evaluate`, więc „tylko odczyt i `Page.*`” nie jest prawdą: metody CDP to `Runtime.evaluate` i `Page.*`, ale strona dostaje zmiany odtwarzania). Odczyt punktu wznowienia przed nawigacją `[defer]` DW-180.
- `[defer]` (adv 14) W4 (wybór niezaufanym `click()`) bez żywego dowodu; klik nawet w wybraną pozycję to działanie na koncie należące do użytkownika. DW-181, J5.
- `[patch]` (adv 15) Test przypinał otwarty panel bez ringu (narysowany > 2 s po ↓), sprzeczny z tabelą kontekstów („Na pozycji panelu”). Łatka: `ringPanel` stawia ring na każdym otwartym panelu bez ringu (po przerysowaniu na wyborze tej kolumny, inaczej na wyborze napisów), o ile odprawa nie jest uzbrojona; test zmieniony.
- `[patch]` (edge 3 = edge 4 = edge 13 claim) Po Back DOM-fokus zostawał na zamykanym panelu do jego usunięcia (~1,2 s), więc zaufany `Space`/strzałka trafiałby w `onKeyDown` panelu. Łatka: `closePanel` przenosi fokus na `[data-uia="player"]` od razu, gdy panel go ma; asercja w teście W5. To samo zamyka edge 4 (fokus nie zależy już od usunięcia panelu po 2 s).
- `[reject]` (edge 5) Back przy otwarciu w drodze (panelu jeszcze nie ma) to `history.back` — Back poza panelem bez zmian (W5, tabela Back); zejście z `watch` woła `resetPanel`, a test „leaving `watch` with the panel open” pokazuje, że pozostały panel nie łapie klawiszy na następnym ekranie.
- `[patch]` (edge 6) `requestPanel` nie sprawdzał terminu otwarcia (tik biegnie dopiero po `screen` `watch`). Łatka: termin czytany też przy ↓.
- `[patch]` (edge 7 = edge 12 claim) Po przejściu W3 Back szedł bez sprawdzenia panelu, więc panel zamknięty w trakcie przejścia dawał `history.back` i OK części d poza odtwarzaczem. Łatka: sprawdzenie `panel` przed Back, problem i `throw`; samotest `panel-closed-in-walk`.
- `[patch]` (vg 1) Zdjęcie nazwy języka z pozycji niewybranej (przejście W3 zapisuje `ring`) bez testu. Łatka: vitest dla obu kolumn z `…-item-Polish`.
- `[patch]` (vg 2) Gałąź „nieczytelny stan strażnika” bez przypadku samotestu. Łatka: `panel-guard-unreadable`.

Podsumowanie: 32 uwagi (po uwadze z każdej soczewki); patch 26 (15 różnych łatek; adv 7, adv 10 i adv 13 częściowo), defer 4 (adv 5 → DW-178, adv 9 → DW-179, adv 11 → `Update` DW-176, adv 14 → DW-181; reszta adv 13 → DW-180), reject 2 (adv 6, edge 5; do tego części adv 7 i adv 10). Nowe testy drivera (6) padają na driverze z `9718fc7` i przechodzą po łatce; trzy nowe przypadki samotestu padają na kroku 14 z `9718fc7`.

### Weryfikacja (ran on UM760)

- `web/`: `npm ci`, `npm run contracts`, `npm run typecheck` kod 0; `npm test` 49 plików, 1864 testy, 0 błędów (`watch-panel.test.ts` 36, `check-watch-panel.test.ts` 6).
- `dotnet test`: 2908, 0 błędów.
- Kontrole scalenia 3 i 4 w Windows PowerShell 5.1 i `pwsh` 7: `tools/check-dpad-verdict.ps1`, `tools/check-watch-keys-prompt.ps1` (15 przypadków PASS), `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, `tools/check-checks-module.ps1`, `tools/check-run-entries.ps1` — każdy kod 0 (pierwszy przebieg `check-dpad-verdict` padł na znaku spoza ASCII w komentarzu `page-expressions.ps1`, poprawione).
- `node --check tools/netflix-watch-panel-probe.mjs` zielony; sondy nie uruchamiano (brief, DW-168).
- Przed żywym przebiegiem: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, porty 9224, 9238, 9433, 9434 wolne, `foreground.lock` brak, zadanie `MediaStation-PauseMeasure` niezarejestrowane. `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` kod 0.
- `tools/check-netflix-dpad.ps1` raz, bez `-EpisodePrompts` (łatki zmieniają driver i kontrolę D-pada): kod 0, `VERDICT PASS`, `problems []`, `excluded []`; dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261110-103335`. Krok 14c: `controlsHidden: true` już według testu drivera (`controlsInDom: false`, więc ↓ przeszło przez budzenie), panel z jednym ringiem inset na `{subtitle, selected: true, last: false}`, `targets [panel]`, `paused` i `t` (22,5 s) bez zmian, `keydown` 3 → 3; przejście ↓ `{subtitle, false}`, ↑ `{subtitle, true}`, ← `{audio, true}`, → `{subtitle, true}`, zawsze 1 inset i 0 zewnętrznych; Back `handled [true]`, `delivered` 1, `screens` 0, panel zamknięty, 0 ringów, `panelStopped` 0. Części d–f po zamknięciu zielone (zaufane klawisze doszły do odtwarzacza przy fokusie przeniesionym od razu na `player`). Zrzut `watch-panel.png`. Na panelu tylko otwarcie, ruch i Back; wyboru napisów i dźwięku nie zmieniano.
- Obserwacje D-pada z Notes epiki: DW-156 nie wrócił (bez problemu `[14] watch-keys-paused-left`, wykluczenie niepotrzebne), DW-126 i DW-150 bez `saw keydown`, DW-146 i DW-147 bez przycisku w kroku 14 (29 odczytów `watch-keys-dom`, wszystkie `prompts []`), DW-151 i DW-154 bez `ring-gap`, DW-152 bez `moved N titles`.
- Konto: pozycja karty `progress-card` przeszła z 17,3 s (przebieg `-095720`) na 22,5 s, w granicy ≤ 10 s każdego kroku 14; konfiguracji kafelka `netflix` nie ruszano. Po przebiegu: 0 procesów MediaStation, brak Edge z `--remote-debugging-port`, `foreground.lock` brak.
