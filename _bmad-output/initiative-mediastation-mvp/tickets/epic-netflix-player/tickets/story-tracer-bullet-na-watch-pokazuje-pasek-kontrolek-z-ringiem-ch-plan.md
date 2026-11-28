---
title: 'Tracer bullet: ↓ na watch pokazuje pasek kontrolek z ringiem, ←/→ chodzą po przyciskach, OK klika, Back chowa pasek'
type: 'feature'
ticket: '6'
created: '2026-11-28'
status: 'built'
baseline_revision: 'ffce0cc438f1a73715d75fb84f3ca8f0cc38e29b'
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
deferred: []
---

<intent-contract>

## Intent

**Problem:** Na `watch` ↓ otwiera od razu panel dźwięku i napisów, a ring nie chodzi po kontrolkach odtwarzacza (DW-198). Strona nie zna fazy klawisza, więc trzymana strzałka przebiegłaby przez cały rząd przycisków (W11).

**Approach:** Kontrakt Core dostaje wymagane pole `repeat: bool` w `action` (AD-7 „Faza `repeat`”), a PageRuntime podaje je jako trzeci argument `onAction`. Driver Netflixa dostaje nowy moduł paska: ↓ budzi pasek niezaufanym ruchem wskaźnika i stawia ring na play/pauzie, ←/→ chodzą po rzędzie z W10, OK klika, Back chowa ring, a pasek wchodzi do łańcucha W6 między panel a przycisk pominięcia. Krok 14c kontroli D-pada idzie przez pasek.

## Boundaries & Constraints

**Always:**
- Łańcuch w `onAction` i `onTick` gałęzi `watch`: `soleTargets` (`limit`, `error`), panel, nakładka, pasek z ringiem, przycisk pominięcia, oglądanie (W6, AD-6 „Pierwszeństwo (W6)”).
- „Pasek ma ring” znaczy: ring PageRuntime stoi na widocznej kontrolce rzędu paska (AD-6 „Stan to ring”). Bez osobnej flagi widoczności. Pasek pokazany przez Netflixa bez ringu nie zmienia klawiszy (W1).
- Rząd przycisków z ringiem (W10), w kolejności dokumentu, tylko widoczne (`shownOnWatch`): `control-play-pause-*`, `control-volume-*`, `control-next`, `control-episodes`, `control-audio-subtitle`, `control-speed`. Bez ringu: `control-nav-back`, `control-flag`, `control-back10`, `control-forward10`, `control-fullscreen-enter`. ←/→ bez zawijania.
- Z paskiem driver mówi tylko niezaufanymi zdarzeniami myszy i wskaźnika. Zaufane klawisze dalej tylko `Space`, `ArrowLeft`, `ArrowRight` (AD-1 bez zmian). Ring przez `withoutScroll` (bez przewijania odtwarzacza, W9).
- `actionResult` z zamkniętej listy, bez nowej wartości (AD-7 „`actionResult` na pasku”, D1).
- Kontrakt przez AD-16: rekordy w Core, typy TS z `npm run contracts`.
- Zachowaj CRLF we wszystkich zmienianych plikach (`git diff --stat` pokazuje tylko zmienione linie). Commity po ścieżkach, po angielsku. Kod i komentarze po angielsku.
- Żywe przebiegi tylko w granicach konta epiki (Notes 2026-11-27): kafelek kontroli albo kopia profilu, tytuł tylko z `progress-card`, pauza i powrót pozycji na końcu.

**Never:**
- Nie klikaj na żywo `control-next` ani pozycji panelu odcinków. OK na `control-next` sprawdza tylko Vitest. Żywa kontrola wysyła OK na pasku tylko przy ringu na `control-audio-subtitle` (D8).
- Bez osi czasu na pasku, ↑/↓ między osią a rzędem, suwaka i panelu głośności (wpis 13.8). Bez paneli odcinków i prędkości, ring na przycisku po zamknięciu panelu przez Netflixa, trzymania paska przy otwartym panelu (wpis 13.7). Bez pamięci ostatniej kontrolki i bez zmian `onPause` (wpis 13.9).
- Bez nowego zaufanego klawisza, metody CDP, nowej wartości `PageActionTarget` i bez niezaufanych zdarzeń klawiatury.
- Nie zmieniaj `overlayButtons`, `CHROME`, `PROMPTS`, `OVERLAY_MAIN` w `watch-dom.ts` ani silnika fokusu (`runtime/focus.ts`).
- Nie dotykaj `config\` użytkownika, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów, release'ów. Nie ustawiaj `hitl`.

## I/O & Edge-Case Matrix

„Rząd” to rząd przycisków z ringiem. Czasy liczone od ostatniego klawisza na pasku.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| ↓ przy oglądaniu, pasek pokazany | `watch-bar.html`, ring brak | ruch `pointermove`+`mousemove` na `player`, ring na `control-play-pause-*`, wynik `ring`, 0 `trustedKey`, panel się nie otwiera | — |
| ↓, pasek schowany | brak `control-*` w DOM | ruch na `player`, wynik `ring`; kontrolki pojawiają się → w pierwszym tiku ring na play/pauzie | kontrolki nie pojawią się do 2,5 s → bez ringu |
| ↓ przy przycisku pominięcia | `watch-skip-intro.html`, ring na `player-skip-intro` | ring na play/pauzie; przycisk bez kliku | — |
| ←/→ w rzędzie | ring na play/pauzie | → ring na następnej widocznej kontrolce rzędu (pomija −10/+10 s), `ring`; na końcu rzędu stoi, `none` | — |
| Klawisz w czasie pokazywania | po ↓, ring jeszcze brak (≤ 2,5 s) | ←/→, ↑, ↓, OK: ring na play/pauzie, gdy kontrolka już widoczna (`ring`), inaczej `none`; 0 `trustedKey`, 0 klików. Back: koniec pokazywania i ruchu, `handled: true` bez `history.back` | — |
| `repeat` w rzędzie | → z `repeat: true` | ring stoi, `none`, licznik chowania od nowa | — |
| ↑ / ↓ na pasku | ring w rzędzie | `none`, licznik od nowa (D1) | — |
| OK na play/pauzie | ring na `control-play-pause-*` | 1 `click()`, `player`, ring zostaje na play/pauzie także po zmianie `data-uia` (D5); 0 `trustedKey` | — |
| OK na następnym odcinku | ring na `control-next` (tylko Vitest) | 1 `click()` na `control-next`, `player` | — |
| OK na dźwięku i napisach | ring na `control-audio-subtitle` | `click()` przycisku z 12.9, panel z ringiem `inset` na wyborze napisów, `panel` | drugie OK w czasie otwierania: `none` |
| OK na głośności, odcinkach, prędkości | ring na nich | nic się nie dzieje, `none`, 0 klików (D1) | — |
| Back w panelu | panel otwarty z paska | panel zamknięty, ring na `control-audio-subtitle`, `handled: true`, licznik od nowa (D2) | przycisk niewidoczny → ruch i ring w pierwszym tiku z przyciskiem |
| Back na pasku | ring w rzędzie | ring znika, ruch się kończy, `handled: true`, bez `history.back`; przy widocznym przycisku pominięcia ring na nim (W5) | — |
| Drugi Back | po Back na pasku | `history.back()` (przy `history.length <= 1` `navigate('/browse')`) | — |
| Trzymanie | ring w rzędzie, bez klawisza | ruch z `onTick` co ≤ 1 s, każdy w innym punkcie niż poprzedni; ostatni ≤ 2,5 s | — |
| Chowanie | bez klawisza (fałszywy zegar) | ring schodzi w pierwszym tiku z niewidoczną kontrolką; najpóźniej 6 s po klawiszu także przy widocznym pasku; po schowaniu OK = `Space` / `play()` | — |
| Netflix chowa pasek | kontrolka z ringiem wypada albo `visibility: hidden` | ring schodzi w tiku (W7); przy widocznym przycisku pominięcia ring na nim | — |
| Nakładka przy pasku | ring w rzędzie, nakładka się pokazuje | tik: ring na głównej akcji nakładki, ruch się kończy, pasek nie wraca; ↓ przy nakładce chodzi po nakładce | — |
| Przycisk przy pasku | ring w rzędzie, przycisk się pokazuje | ring zostaje w rzędzie; OK klika kontrolkę paska, nie przycisk | — |
| Oglądanie bez paska | ring brak | OK `Space`/`play()`, ←/→ `ArrowLeft`/`ArrowRight` (także `repeat: true`), ↑ `none` | — |
| Zły `payload` | `action` bez `repeat` albo z `repeat` nie-bool | runtime rzuca, wynik dostarczenia `error`, driver niewołany | — |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md). Wszystkie pliki niżej mają CRLF, poza `tools/fixtures/page-deliver-expression.txt` (bez końca linii).

Core (kontrakt `repeat`, AD-7, AD-16):
- `src/MediaStation.Core/Contracts/PageMessages.cs` -- `PageAction(PageActionKey Key)` l. 471 → dodaj `[property: JsonRequired] bool Repeat`. Opisy `Player` l. 507 i `Panel` l. 516 poszerz o pasek (AD-7: opis, bez zmiany listy).
- `src/MediaStation.Core/Contracts/AppCommands.cs` -- `SendPageAction` l. 42 → `(long CmdId, string AppId, PageActionKey Key, [property: JsonRequired] bool Repeat, [property: JsonRequired] bool AdoptionPending)`, bez wartości domyślnej.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs` -- l. 53 `new SendPageAction(..., key, action.Phase == ActionPhase.Repeat, app.AdoptionPending)`; `PageKeyOf` l. 71 bez zmian.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- l. 208 `new PageAction(command.Key, command.Repeat)`; `ActionData` l. 410 dostaje `["repeat"] = command.Repeat` (D6).
- Testy: `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs` (round trip l. 834–843 z `"repeat"`, brak `repeat` → `JsonException`, `Page_command_flags_have_no_default_value` l. 894 + `Repeat`, listy `required` l. 1414–1415), `OrchestratorActionTests.cs` (l. 138–170: `Repeat` true przy `ActionPhase.Repeat`, false przy `Press`), `BrowserHostTests.Transport.cs` (l. 19, 71, 98, 140, 160), `BrowserHostTests.ActionResult.cs` l. 16, `CommandRouterTests.cs` l. 110–122, `MissingHostPortTests.cs` l. 92, `MoonlightHostTests.cs` l. 1202; złoty plik `tools/fixtures/page-deliver-expression.txt` (koperta z `"repeat":false`).

PageRuntime:
- `web/page/runtime/driver.ts` -- `onAction(key, api, repeat: boolean)` l. 32, JSDoc: driver czyta fazę tylko tam, gdzie reguła ekranu ją rozróżnia.
- `web/page/runtime/runtime.ts` -- handler `action` l. 146–163: `repeat` musi być `boolean`, inaczej `throw new Error('action: zły payload')` jak przy złym `key`; `driver.onAction(key, api, repeat)`. Usługa bez drivera bez zmian.
- `web/contracts/generated/page-action.ts` -- generowany, nie edytuj ręcznie.

Driver Netflixa:
- `web/page/drivers/netflix/watch-bar-controller.ts` (nowy, CRLF) -- stan i reguły paska według wzoru `watch-panel-controller.ts` (stan modułu, eksportowane funkcje, import tylko z `watch-dom.ts`, nigdy z `driver.ts`). Stałe i stan w D3. Eksport: `barHasRing(document, focus)`, `barPending()` (↓ czeka na kontrolkę), `showBar(document, focus, target?)` (↓ i Back z panelu), `barAction(key, repeat, document, focus)` (klawisz przy ringu w rzędzie, `ActionTarget`), `syncBar(document, focus)` (tik), `dropBar(focus)` (Back, nakładka), `resetBar(focus)` (wyjście z `watch`).
- `web/page/drivers/netflix/watch-dom.ts` -- przenieś tu `dispatchMouse` z `watch-panel-controller.ts` l. 117–130 z opcjonalnym przesunięciem punktu `{ dx, dy }` (D4); stała `PLAYER` (`[data-uia="player"]`). `overlayButtons`, `CHROME`, `PROMPTS`, `OVERLAY_MAIN` bez zmian.
- `web/page/drivers/netflix/watch-panel-controller.ts` -- import `dispatchMouse` z `watch-dom.ts`. `panelAction` l. 255: ↓ bez otwartego panelu już nie otwiera panelu (zwraca `null`; pasek przejmuje ↓). Nowy eksport `openPanelFromBar(document, focus): ActionTarget` = `requestPanel` l. 192 bez drogi budzenia (przycisk jest widoczny, bo ma ring): ponowne wzięcie panelu po nieudanym zamknięciu (`failedClose`, W7), blokada drugiego OK w czasie `panelOpening` (`none`), potem `clickPanelButton` (`panel`). Gałąź budzenia (`panelOpening.clicked === false` w `syncPanel` l. 298–305) usuń, bo nikt jej już nie uruchamia. Komentarz nagłówka i komentarze o „only ↓ takes it back” → OK na przycisku paska.
- `web/page/drivers/netflix/driver.ts` -- `onAction` gałąź `watch` l. 549–587: po `panelAction` i gałęzi nakładki (l. 558–568) wstaw: `if (barHasRing(...) || barPending()) return barAction(key, repeat, ...)`; potem `if (key === 'down') return showBar(...)` (przy przycisku i przy oglądaniu); dalej `syncPrompt`, OK na przycisku, wideo, `WATCH_KEYS` bez zmian. Podpis `onAction(key, { document, focus, trustedKey }, repeat)`. `syncPrompt` l. 386: przy pasku z ringiem tylko zapamiętuje przycisk (jak przy panelu). `onTick` l. 700–705: `syncPanel`; nakładka; przy nakładce `dropBar`; bez nakładki `syncBar`, potem `syncPrompt`. `onBack` l. 718–733: panel bez nakładki → `closePanel` i `showBar(document, focus, control-audio-subtitle)` (D2) zamiast `syncPrompt`; potem pasek z ringiem albo oczekujące pokazanie → `dropBar`, `syncPrompt`, `return true`; inaczej `history.back()`. `onScreen` l. 659–663: przy wyjściu z `watch` też `resetBar(focus)`. Nagłówek l. 6–11: opis paska zamiast „↓ opens Netflix's audio and subtitle panel”. `onPause` bez zmian (wpis 13.9).
- Testy (CRLF): nowy `web/page/drivers/netflix/watch-bar.test.ts` (fixture'y `watch-bar.html`, `watch.html`, `watch-skip-intro.html`, `watch-next-episode.html`, `watch-still-watching.html`; pomocniki jak w `watch-interrupt.test.ts` l. 136: `press(key, repeat = false)` zwraca `target` z `actionResult` po `id`, `tick`, `ringed`, `trusted`, `clicks`; `vi.useFakeTimers()` dla 5 s i 6 s). `watch-panel.test.ts` -- `startInPanel` l. 169 i każde `press('down')`, które otwiera panel (39 miejsc), → droga przez pasek (↓, → do `control-audio-subtitle`, OK); przypadki budzenia kontrolek przez ↓ panelu przechodzą do `watch-bar.test.ts` jako budzenie paska; „only ↓ takes it back” → OK na przycisku paska. `watch-keys.test.ts` l. 306 i `watch-prompts.test.ts` l. 394–409 (↓ otwierał panel) → ↓ pokazuje pasek. `runtime.test.ts`, `action-result.test.ts` -- `repeat` w `payload` i przypadki złego `repeat`. Każdy pomocnik `press`, który buduje `payload: { key }` (18 plików z `grep -rln "payload: { key" web/page`), dostaje `repeat: false`; bezpośrednie `netflixDriver.onAction(` w `check-watch-panel.test.ts`, `check-watch-prompt.test.ts`, `focus-progress-row.test.ts` dostają trzeci argument `false`.

Kontrola D-pada (krok 14c, D8):
- `tools/check-netflix-dpad/steps-14-watch-keys.ps1` -- `Test-WatchPanel` l. 161–251 i opis kroku l. 35–56: droga przez pasek z D8. Znacznik `watch-panel:` (DW-179) i jego obsługa l. 424–438 zostają; nowe zatrzymania paska używają tego samego znacznika.
- `tools/check-netflix-dpad/page-expressions.ps1` -- `$WatchProbeTemplate` l. 281–299: pole `ringUia` (`data-uia` jedynego zewnętrznego ringu, gdy zaczyna się od `control-`, inaczej `null`) i `barShown` (widoczny `control-*` w `watch-video`). Strażnik (`$WatchPromptGuardTemplate`, l. 344–390, i `$WatchPromptStateExpression`): liczy i zatrzymuje też klik w `control-next` (`nextStopped`), a stan go podaje.
- `tools/check-watch-keys-prompt.ps1` -- symulowany odtwarzacz l. 98 i przypadki l. 262–460: ↓ pokazuje pasek z ringiem na play/pauzie, → przesuwa ring, OK na `control-audio-subtitle` otwiera panel, Back w panelu stawia ring na przycisku, Back na pasku zdejmuje ring; przypadki zatrzymań paska.
- `tools/check-netflix-dpad.ps1` -- tylko gdy zmienia się opis kroku 14 albo jego werdykt; `tools/check-dpad-verdict.ps1` biegnie bez zmian.

Dokumenty (stan kodu, jak w 13.5):
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- l. 202 i l. 258 („Do wpisu 13.6 `action` nie ma …”), l. 219 („Do wpisu 13.6 driver nie ma paska …”), l. 233 („Stan kodu (wpis 13.5 …) … Wpis 13.6 wstawia pasek …”): stan po wpisie 13.6. Reguły bez zmian.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- l. 200 „Stan drivera” i ostatnie zdanie W6 l. 226: stan po wpisie 13.6. Reguły bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-198: `Update 2026-11-28 (auto), Dev 13.6` (pasek z ringiem, ←/→, OK, Back; co zostaje dla 13.7–13.9).
- Świeży worktree: `web/node_modules` nie istnieje, więc najpierw `npm ci` w `web/`.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs`, `src/MediaStation.Core/Contracts/AppCommands.cs`, `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs`, `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs` -- pole `Repeat` według Code Map i D6 -- AD-7 „Faza `repeat`”.
- [x] `tests/MediaStation.Core.Tests/*.cs`, `tools/fixtures/page-deliver-expression.txt` -- nowe wywołania konstruktorów i testy: round trip z `"repeat":false` i `"repeat":true`, `sendPageAction` bez `repeat` daje `JsonException`, schemat `page-action` ma `repeat` w `required`, `Repeat` bez wartości domyślnej, Orchestrator: `press` → `false`, `repeat` → `true` dla każdej strzałki, OK zawsze `false`, log `pageActionDelivered` z `repeat` -- AD-16.
- [x] `web/page/runtime/driver.ts`, `web/page/runtime/runtime.ts` -- trzeci argument i walidacja `repeat`; testy w `runtime.test.ts` (driver dostaje `true`/`false`; brak i zły typ → `error`, driver niewołany) -- AD-7.
- [x] `web/page/drivers/netflix/watch-dom.ts`, `web/page/drivers/netflix/watch-panel-controller.ts` -- `dispatchMouse` i `PLAYER` w `watch-dom.ts`; `panelAction` bez ↓; `openPanelFromBar`; usunięta droga budzenia panelu -- ↓ należy do paska (W1).
- [x] `web/page/drivers/netflix/watch-bar-controller.ts` -- nowy moduł paska według D3–D5 -- AD-6 „Pasek kontrolek na `watch`”.
- [x] `web/page/drivers/netflix/driver.ts` -- łańcuch W6 z paskiem w `onAction`, `onTick`, `onBack`, `onScreen`, `syncPrompt` według Code Map; nagłówek -- W1, W5, W6, W7, W10, W11.
- [x] `web/page/drivers/netflix/watch-bar.test.ts` -- przypadki każdego wiersza macierzy (bez wiersza „Zły `payload`”, który jest w `runtime.test.ts`), z fałszywym zegarem dla 5 s, 6 s i odstępu ruchu ≤ 1 s, z różnym punktem każdego ruchu, z obu przyciskami pominięcia i z nakładką -- dowód na fixture'ach.
- [x] `web/page/drivers/netflix/watch-panel.test.ts`, `watch-keys.test.ts`, `watch-prompts.test.ts`, pomocniki `press` w 18 plikach, 3 bezpośrednie wywołania `onAction` -- droga przez pasek i `repeat: false` według Code Map; zachowanie panelu (W3, W4, W6, W7, DW-201) bez zmian poza otwarciem i Back -- regresja 12.9 i 12.14.
- [x] `tools/check-netflix-dpad/steps-14-watch-keys.ps1`, `tools/check-netflix-dpad/page-expressions.ps1`, `tools/check-watch-keys-prompt.ps1` -- krok 14c przez pasek według D8 i self-test -- verify wpisu.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md`, `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- zdania o stanie kodu i `Update` DW-198 według Code Map -- opis zgodny z kodem.
- [x] Żywe przebiegi w etapie dev (raz, decyzja briefu; nowy krok kontroli biegnie na żywo już w dev): po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei `tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-smoke.ps1`; w Implementation Notes: maszyna, kod wyjścia, katalog dowodów, czerwone kroki z D9.

**Acceptance Criteria:**
- Given gałąź po zmianach, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then każde kończy się kodem 0, a wypis Vitest ma przypadki każdego wiersza macierzy w `watch-bar.test.ts` i przypadki `repeat` w `runtime.test.ts`.
- Given gałąź po zmianach, when biegnie `dotnet test` (rozwiązanie `MediaStation.slnx`), then kod 0, z testami: `action` i `sendPageAction` niosą `repeat`, `sendPageAction` bez `repeat` daje `JsonException`, Orchestrator daje `Repeat: true` tylko dla strzałki w fazie `repeat`.
- Given chwilowe usunięcie gałęzi paska z `onAction` (↓ jak przed zmianą), when `npm test`, then przypadki ↓, ←/→, OK i Back z `watch-bar.test.ts` dają FAIL; po cofnięciu PASS.
- Given gałąź po zmianach, when biegną `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1`, then każdy kończy się kodem 0.
- Given aplikacja z gałęzi na bieżącej maszynie, when biegnie `tools/check-netflix-dpad.ps1`, then kod 0, a dowody mają rekordy kroku 14c z D8: ring na play/pauzie po ↓, ring przesunięty po →, ring i widoczny pasek 4 s po klawiszu, panel otwarty przez OK na `control-audio-subtitle`, ring na tym przycisku po Back w panelu, brak ringu i ten sam `/watch` po Back na pasku; albo tylko czerwony krok z D9.
- Given aplikacja z gałęzi, when biegną `tools/check-netflix-pause.ps1` i `tools/check-smoke.ps1`, then każdy kończy się kodem 0 albo tylko czerwonym krokiem z D9.
- Given `git diff --stat ffce0cc438f1a73715d75fb84f3ca8f0cc38e29b`, when czytasz liczby linii, then każdy zmieniony plik pokazuje tylko zmienione linie (CRLF), a `runtime/focus.ts` i `config\` nie są na liście.

## Implementation Notes

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md), 2026-11-28, Dev 13.6 (Sonnet 5.5).

**Co powstało.**
- Core: `PageAction(Key, [JsonRequired] Repeat)` i `SendPageAction(CmdId, AppId, Key, [JsonRequired] Repeat, [JsonRequired] AdoptionPending)` bez wartości domyślnej; Orchestrator daje `Repeat: true` tylko dla strzałki w fazie `repeat`; `BrowserHost` niesie `Repeat` w kopercie i w logu `pageActionDelivered` i `pageActionDropped` (D6). Opisy `Player` i `Panel` w `PageActionTarget` poszerzone o pasek. Złoty plik `tools/fixtures/page-deliver-expression.txt` ma `"repeat":false`.
- PageRuntime: `onAction(key, api, repeat)`; runtime rzuca `action: zły payload` bez `repeat` albo z `repeat` nie-bool (także dla usługi bez drivera, bo walidacja idzie przed wyborem drivera).
- Driver Netflixa: nowy `watch-bar-controller.ts` (stan i reguły paska, D3–D5), `dispatchMouse` z przesunięciem i `PLAYER` w `watch-dom.ts`, `openPanelFromBar` zamiast `requestPanel` w `watch-panel-controller.ts` (gałąź budzenia panelu usunięta), łańcuch W6 z paskiem w `onAction`, `onTick`, `onBack`, `onScreen` i `syncPrompt` w `driver.ts`.
- Kontrola D-pada: krok 14c przez pasek (D8) w `steps-14-watch-panel.ps1` (nowy plik) i `steps-14-watch-keys.ps1`; sonda ma `ringUia` i `barShown`; strażnik zatrzymuje i liczy klik w `control-next` (`nextStopped`); self-test `check-watch-keys-prompt.ps1` ma symulowany pasek i 5 nowych przypadków.
- Dokumenty: stan kodu w architekturze (AD-6, AD-7) i EXPERIENCE (W6, stan drivera), `Update` DW-198.

**Decyzje przy budowie (auto, 2026-11-28).**
- `panelAction` nie rezygnuje już z otwarcia przy OK ani ↓ (tylko przy ←/→/↑): drugie OK na przycisku w czasie otwierania ma dać `none` (D1), a OK bez ringu na pasku wywołuje `giveUpOpening` w `driver.ts`.
- `openPanelFromBar` daje `none`, także gdy zamykany przez driver panel jeszcze stoi w DOM (`panelClosing`, W7: „przez pierwsze ok. 2 s OK nic nie robi”); po nieudanym zamknięciu (`failedClose`) OK bierze panel z powrotem bez kliku.
- Krok 14c akceptuje ring na `control-play-pause-*` (prefiks), nie dokładnie `-play`, bo `data-uia` zależy od stanu odtwarzania; rzeczywisty `ringUia` idzie do dowodów. Krok (5) idzie `→` do pięciu razy do `control-audio-subtitle`; każdy klawisz musi zmienić ring, inaczej zatrzymanie `watch-panel:` przed OK i Back.
- Stop `watch-panel:` czeka do 8 s, aż ring paska zejdzie (6 s po klawiszu), zanim cofnie pozycję strzałkami (z ringiem strzałka przesunęłaby ring, a nie przewinęła).
- Funkcje paska i panelu kroku 14 poszły do `steps-14-watch-panel.ps1`, bo `steps-14-watch-keys.ps1` przekroczył limit 600 linii (`check-dpad-verdict.ps1`, `split-files`); lista `$dpadFiles` i kolejność dot-source w `check-netflix-dpad.ps1` zaktualizowane.
- `onPause` bez zmian (wpis 13.9): po `pause` ring paska schodzi sam po 6 s; testy `watch-panel.test.ts` (W8) czekają `BAR_RING_MS` przed „OK wznawia”.
- Testy `watch-panel.test.ts`: otwarcie panelu to droga ↓, →, OK (`openByBar`); testy budzenia kontrolek przez ↓ panelu przeszły do `watch-bar.test.ts`; `record` pomija ruchy `pointermove`/`mousemove` na odtwarzaczu (to sprawa paska).

**Dowody na UM760 (żywe, raz w dev, 2026-11-28).**
- `dotnet test MediaStation.slnx`: 5441 zaliczonych, 1 pominięty (DW-301 opt-in), 0 błędów.
- `web`: `npm run contracts`, `npm run typecheck` kod 0; `npm test` 55 plików, 2199 testów, 0 błędów (`watch-bar.test.ts` 38, `runtime.test.ts` z przypadkami `repeat`).
- Mutacja z AC3: bez gałęzi paska w `onAction` `watch-bar.test.ts` daje 30 FAIL z 38; po cofnięciu 38 PASS.
- `tools/run-all-check-selftests.ps1`: PASS, 24 kontrole × 2 edycje (5.1 i pwsh 7); `check-watch-keys-prompt.ps1`, `check-dpad-verdict.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`, `check-checks-module.ps1`, `check-run-entries.ps1`: kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem po kolei: `tools/check-netflix-dpad.ps1` kod 0, `VERDICT PASS`, katalog dowodów `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261128-064812`, bez znanego czerwonego kroku (krok 14 przeszedł w całości, także `watch-keys-paused-left`); rekordy 14c: `watch-keys-bar` (ring `control-play-pause-play` po ↓, → `control-volume-medium`, po 4 s ten sam ring i `barShown` true, ← z powrotem, → do `control-audio-subtitle`, wszystkie `pageActionResult` = `ring`), `watch-keys-panel-open`, `watch-keys-panel-walk`, `watch-keys-panel-back` (`handled` true, ring na `control-audio-subtitle`, `panelStopped` 0, `nextStopped` 0), `watch-keys-bar-back` (`handled` true, 0 `pageScreen`, 0 ringów); zrzuty `watch-bar.png`, `watch-panel.png`.
- `tools/check-netflix-pause.ps1` kod 0, `VERDICT PASS`, katalog `netflix-pause-evidence-20261128-065835`; krok 8e zielony za pierwszym razem (DW-255 się nie ujawnił).
- `tools/check-smoke.ps1` (krok 5, `--smoke netflix`) kod 0, `VERDICT PASS`, katalog `smoke-evidence-20261128-070822`.
- Log aplikacji z przebiegu D-pada: `pageActionDelivered` ma `repeat: true` dla 30 powtórzeń trzymanego → i `false` dla pierwszych naciśnięć.
- Wpływ na wydanie Core i hotfix drivera: w D6 i w AD-7 („Faza `repeat`”, stan kodu); pole przychodzi z następnym `v<semver>`, a hotfix drivera dla wersji sprzed 13.6 nie dostarczy paska.
- Nie dotyczy na żywo: OK na `control-next` i prawdziwy pilot (Notes epiki 2026-11-27; Vitest sprawdza klik, a zbiorczy odbiór na UM760 pilot).

## Plan Change Log

### 2026-11-28 — Dev 13.6, odczyt „4 s po klawiszu” w kroku 14c (auto)
- Wyzwalacz: żywy przebieg 2 (`netflix-dpad-evidence-20261128-080305`) dał `watch-keys-bar-hold` czerwony: ring i pasek zniknęły przed odczytem. Odczyt szedł po `Start-Sleep 4` za kontrolami klawisza, czyli około 5 s po klawiszu, a Netflix chowa pasek 2,5–2,9 s po ostatnim ruchu drivera (ostatni ruch najpóźniej 2,5 s po klawiszu). Lens przeglądu zgłosił to dwa razy (Blind 6, Edge 5), a ja odrzuciłem to zbyt szybko, dopóki żywy przebieg tego nie obalił.
- Zmiana: D8 punkt (3) liczy 4 s od klawisza (stoper przed naciśnięciem, `Start-Sleep` na resztę), a nie od końca jego kontroli; reszta D8 bez zmian.
- Stan, którego unika się: odczyt na granicy czasu chowania Netflixa (fałszywa czerwień).
- KEEP: ring i pasek trzymane przez ruchy drivera ponad 2,5 s Netflixa; zatrzymanie `watch-panel:` przed OK i Back przy każdym błędzie paska.

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 32 findings — high 0, medium 2, low 24, false 6, maybe-false 0 (14 blind hunter, 7 edge case hunter, 3 verification gap and 3 of its other findings, 5 rows of the descriptive intent auditor; the two medium rows are one entry, same root cause)
- findings:
  - `[low]` `[reject]` Blind 1: Problem text "with the panel open, so no way back" also covers a bar ring — cosmetic; the text is asserted by two self-test cases, and the `returnSkipped` record names the ring.
  - `[low]` `[patch]` Blind 2: no self-test case for the "bar still has the ring" stop branch — added case `bar-ring-stays-after-stop` (`barExpires` false).
  - `[low]` `[patch]` Blind 3: `$here.t` read with `$here` null in the stop handler — guarded with `$null -ne $here`.
  - `[low]` `[reject]` Blind 4: no self-test cases for the hold, left and walk stops and a wrong target — the paths are straight-line code of the same shape as the covered `bar-ring-stuck`; the live run passed all of them; a fix is five more simulator cases.
  - `[low]` `[reject]` Blind 5: step (9) does not assert the bar is hidden — Netflix hides its bar about 2.5 s after Back, so such an assertion would be flaky; AD-6 "Schowanie" says the driver only drops the ring and stops the moves.
  - `[low]` `[reject]` Blind 6: the 4 s hold of 14c is tight against the 5 s hide — last driver move at most 2.5 s after the key plus 2.5-2.9 s of Netflix (13.1), the check reads at about 4.6 s; the live run passed; D8 fixes the 4 s.
  - `[low]` `[patch]` Blind 7: wrong "sixth place" comment in the simulator — corrected.
  - `[low]` `[reject]` Blind 8: Back in the panel loses the ring when the buttons do not show within 2.5 s — Netflix shows them about 1 s after a move (measurement 13.1); a longer wait adds a state without a measured case.
  - `[low]` `[patch]` Blind 9: a held arrow sent a move on each repeat — `barAction` sends the move only for a press; the tick holds the bar; test changed to 0 moves for repeats.
  - `[false]` `[reject]` Blind 10: the strict `repeat` check in the runtime fails a bundle and a host of different releases — decided in D6 and AD-7 (runtime and Core come in one release; hotfix of the driver does not replace `runtime.js` of another release).
  - `[medium]` `[patch]` Blind 11: `BrowserHost` tests never send `Repeat: true` — added `The_phase_of_the_key_reaches_the_page_and_the_log` (envelope and log, both values), the same as Gap 1.
  - `[low]` `[patch]` Blind 12: formatting slips (joined comment line, `});});`, two asserts on one line, missing blank lines, no final newline in `watch-dom.ts`) — all fixed.
  - `[low]` `[reject]` Blind 13: Polish in new test titles — the files (`runtime.test.ts`, `bundle.dom.test.ts`) are Polish already and AGENTS.md says not to change a file's language for a small edit.
  - `[low]` `[reject]` Blind 14: OK on volume, episodes and speed is `none` without feedback — D1 and DW-198 `Update` record it for 13.7 and 13.8.
  - `[low]` `[reject]` Edge 1: `barPending()` ignores `pending.until` — the tick lapses it within 250 ms, and a hidden page has no keys.
  - `[low]` `[reject]` Edge 2: a key after `pending.until` before the tick still rings the button — the same 250 ms window, same effect as a key at 2.4 s.
  - `[low]` `[reject]` Edge 3: two shown elements of one slot make `findIndex` return -1 — Netflix has one element per control (13.1 table); a guard would add a rule without a case.
  - `[low]` `[patch]` Edge 4: Back with the bar ringed and an overlay shown since the last tick only hid the bar — `onBack` takes the bar branch only without an overlay; test added.
  - `[low]` `[reject]` Edge 5: hold of 14c fragile — same as Blind 6.
  - `[low]` `[patch]` Edge 6: a guard state that cannot be read after the second Back went unnoticed — problem `watch-keys-bar-back: the guard state could not be read` added.
  - `[low]` `[patch]` Edge 7: claims of CRLF and line structure — three joined lines fixed (same as Blind 12); `git diff --stat` shows only changed lines.
  - `[medium]` `[patch]` Gap 1: no test sends `SendPageAction.Repeat: true` through `BrowserHost` — added `The_phase_of_the_key_reaches_the_page_and_the_log` (theory over false and true).
  - `[low]` `[patch]` Gap 2: probe fields `ringUia` and `barShown` have no Vitest — added a case in `check-watch-panel.test.ts` on `watch-bar.html` (ring on a control, ring on a non-control, no controls in DOM); they were also proven by the live run.
  - `[low]` `[patch]` Gap 3: `giveUpOpening` for OK outside the bar has no test that fails without it — added "OK on the audio button, then the bar goes before the panel is drawn".
  - `[low]` `[patch]` Gap other 1: joined comment line in `steps-14-watch-keys.ps1` — fixed.
  - `[low]` `[patch]` Gap other 2: two assertions on one line in `BrowserHostTests.Transport.cs` — split.
  - `[low]` `[patch]` Gap other 3: `});});` and a missing blank line — fixed.
  - `[false]` `[reject]` Auditor 1: "Back chowa pasek" is ring and moves removed, not the bar gone — AD-6 "Schowanie" (driver does not hide the bar with an event; Netflix hides it itself).
  - `[false]` `[reject]` Auditor 2: second Back with a bar Netflix shows without a ring is `history.back` — W1 and AD-6 "Stan to ring": a bar without a ring changes no key.
  - `[false]` `[reject]` Auditor 3: hide timing (5 s, 6 s) is checked in jsdom with a scripted Netflix, the live check holds 4 s — the 5 s and 6 s are rules of the driver (fake clock); live holds are D8.
  - `[false]` `[reject]` Auditor 4: `repeat` read in the row only, no test of the live host sending `repeat: true` — the live D-pad run logged 30 `pageActionDelivered` with `repeat: true`; Core and BrowserHost tests added.
  - `[false]` `[reject]` Auditor 5: split of step 14 into a new file and the live gates are outside the diff — the split is the line limit of `check-dpad-verdict.ps1` (`split-files`); the live gates ran in dev (Implementation Notes).

## Design Notes

**D1. Zakres OK i strzałek w 13.6 (2026-11-28 (auto), Plan 13.6).** Pasek ma w 13.6 jeden rząd: przyciski z W10, bez osi czasu. OK na play/pauzie i na `control-next` to `click()` (`player`). OK na `control-audio-subtitle` otwiera panel z 12.9 przez `click()` (`panel`), bo AD-6 („od wpisu 13.6 OK na przycisku `control-audio-subtitle` paska”) i verify (krok 14c „drogą przez pasek”) tego wymagają, a bez tego J5 przestałby działać między wpisami. OK na głośności, odcinkach i prędkości daje `none` bez kliku: niezaufany `click()` głośności przełącza wyciszenie (W3), a panele otwierane najechaniem budują 13.7 i 13.8. ↑ w rzędzie i ↓ w rzędzie to `none` (AD-7); ↑ na oś czasu dodaje 13.8. Każdy klawisz przy ringu w rzędzie, także `none`, liczy czas chowania od nowa (W11). Zdanie wpisu 13.7 „Dzisiejsze ↓ prosto do panelu … znika” spełnia już ten wpis.

**D2. Back w panelu (2026-11-28 (auto)).** Bez nakładki Back zamyka panel (`closePanel`) i woła `showBar` z celem `control-audio-subtitle`: ruch budzący, ring na przycisku od razu albo w pierwszym tiku, w którym jest widoczny, licznik od nowa (W5). Przy nakładce Back zamyka panel i wychodzi jak dziś (W6). Nieudane zamknięcie (DW-201, W7): panel bierze z powrotem OK na `control-audio-subtitle`, a nie ↓.

**D3. Stan i czasy paska.** Moduł trzyma: czas ostatniego klawisza na pasku (`barKeyAt`), czas ostatniego ruchu, oczekujące pokazanie (cel i termin), kontrolkę z ringiem i jej miejsce (`slot`), licznik punktów ruchu. Stałe: `BAR_NUDGE_MS = 750` (ruch z tiku, gdy od ostatniego minęło ≥ 750 ms; tik co 250 ms daje odstęp ≤ 1 s), `BAR_HOLD_MS = 2500` (ostatni ruch i koniec oczekiwania na kontrolkę po ↓), `BAR_RING_MS = 6000` (ring schodzi najpóźniej po tym czasie). Każdy klawisz przy ringu w rzędzie wysyła ruch od razu. Klawisz w czasie oczekującego pokazania należy do paska: stawia ring na celu, gdy kontrolka jest już widoczna, a inaczej daje `none`, bez zaufanego klawisza i bez kliku; Back kończy pokazanie (macierz). Ring, który nie stoi już na kontrolce rzędu (nakładka, Back, `set` z innej gałęzi), kończy ruch: `syncBar` nie wysyła ruchu bez ringu w rzędzie i bez oczekującego pokazania. Ring stawia tylko `set` przez `withoutScroll` z wariantem `outset`.

**D4. Ruch.** `pointermove` i `mousemove`, `bubbles`, `buttons: 0`, bez `over`, `enter` i opuszczenia, na `[data-uia="player"]` w `watch-video`. Punkt to środek odtwarzacza z przesunięciem z cyklu kilku pikseli, zawsze innym niż przy poprzednim ruchu, bo ten sam punkt drugi raz nie budził paska (pomiar 13.1). Przykład:

```ts
const NUDGE = [[-3, 0], [3, 0], [0, -3], [0, 3]] as const;
let nudges = 0;
function nudgeBar(player: HTMLElement): void {
  const [dx, dy] = NUDGE[nudges++ % NUDGE.length]!;
  dispatchMouse(player, ['pointermove', 'mousemove'], { dx, dy });
}
```

**D5. Miejsce kontrolki (`slot`).** Miejsce to rodzaj z W10: `play-pause` (`control-play-pause-*`), `volume` (`control-volume-*`), `next`, `episodes`, `audio-subtitle`, `speed`. Netflix zmienia `data-uia` play/pauzy po kliku. Gdy element z ringiem wypadnie z DOM, a kontrolka tego samego miejsca jest widoczna, ring wraca na nią przy klawiszu i w tiku (W10: „ring zostaje na przycisku”), bez zmiany licznika. Bez takiej kontrolki ring schodzi (W7).

**D6. `repeat` i wydanie Core (AD-13, AD-16, AD-17).** `PageAction.Repeat` i `SendPageAction.Repeat` są wymagane, bez wartości domyślnej w C#. `true` daje tylko strzałka z `ActionPhase.Repeat`; `press` strzałki i OK mają `false`. Log `pageActionDelivered` i `pageActionDropped` dostaje pole `repeat`, żeby dowody kroku f pokazały fazę na stronie; poziomy logu bez zmian. Skutek dla wydania: pole przychodzi tylko z wydaniem Core (następny `v<semver>`, AD-17). Hotfix drivera buduje się z tagu zainstalowanej wersji, więc dla wersji sprzed 13.6 nie zna `repeat` (generowany kontrakt bez pola) i paska nie dostarczy. Po wydaniu z tym wpisem hotfix drivera tej wersji może czytać `repeat`. Ścisła walidacja w runtime jest bezpieczna, bo runtime i Core przychodzą razem w jednym wydaniu.

**D7. Kolejność w kodzie.** `onAction` (`watch`): `soleTargets`, brak `WATCH_VIEW` → `none`, `panelAction`, nakładka, `barHasRing` albo `barPending` → `barAction`, `down` → `showBar`, `syncPrompt` i OK na przycisku, wideo, `WATCH_KEYS`. `onTick` (`watch`): `syncPanel`, nakładka (przy niej `dropBar`), `syncBar`, `syncPrompt`. Zejście ringu z paska w tiku i przy Back daje w tym samym przebiegu ring na widocznym przycisku pominięcia (W5, W6).

**D8. Krok 14c przez pasek (żywa kontrola).** Po części c (strzałki i ↑ na pauzie) i po oczekiwaniu ≤ 10 s na schowane kontrolki (jak dziś): (1) ↓: w 3 s jeden zewnętrzny ring, `ringUia` = `control-play-pause-play`, 0 ringów `inset`, `paused` i `t` bez zmian, 0 `trustedKeyDispatched`, `keydown` bez zmian, `pageActionResult [ring]`, zrzut `watch-bar.png`; (2) →: `ringUia` to inna kontrolka rzędu W10, `[ring]`; (3) 4 s bez klawisza: ten sam `ringUia`, `barShown` true (ruch trzyma pasek ponad 2,5 s Netflixa); (4) ←: ring z powrotem na play/pauzie, `[ring]`; (5) → najwyżej 5 razy, aż `ringUia` = `control-audio-subtitle`, każdy klawisz zmienia `ringUia`; (6) OK tylko przy `ringUia` = `control-audio-subtitle`: panel z jednym ringiem `inset` na wyborze napisów w 5 s, 0 ringów zewnętrznych, `[panel]`; (7) przejście po panelu jak dziś (cztery strzałki, bez OK); (8) Back: w 3 s panel zamknięty, `ringUia` = `control-audio-subtitle`, `pageBackResult {handled: true}`, 0 nowych `pageScreen`; (9) Back: w 2 s 0 ringów obu wariantów, `handled: true`, 0 nowych `pageScreen`, `paused` i `t` bez zmian; potem część d (OK wznawia) jak dziś. Każdy klawisz bez zaufanego klawisza (`Press-WatchKeyDom`). Brak ringu w (1), ring bez zmiany w (2), (4), (5) albo ring poza `control-audio-subtitle` przed (6) to problem i zatrzymanie znacznikiem `watch-panel:` przed OK i Back (Back bez ringu to `history.back`, a OK mógłby trafić w `control-next`). Strażnik zatrzymuje każdy klik w `control-next` (`nextStopped` różne od 0 to problem). Rekordy: `watch-keys-bar` (kroki 1–5), `watch-keys-panel-open`, `watch-keys-panel-walk`, `watch-keys-panel-back`, `watch-keys-bar-back`; evidence ma tylko `data-uia` kontrolek, liczby i wartości logiczne.

**D9. Znane czerwone kroki bramek (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, wyłącznie problem `watch-keys-paused-left` (DW-156); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255), a pierwszy przebieg z czerwonym 8e powtórz raz. Krok 14 nie idzie do `$ExcludedSteps` przed przebiegiem: każdy inny problem kroku 14, także paska, to `fail`. Ekran `limit` daje „nie dotyczy” z powodem.

## Verification

**Commands:**
- `npm ci` w `web/` (świeży worktree) -- expected: kod 0.
- `npm run contracts`, potem `npm run typecheck`, potem `npm test` w `web/` -- expected: każde kod 0.
- `dotnet test` w katalogu repo -- expected: kod 0 (znany flake DW-348 `SingleInstanceTests.An_abandoned_mutex_is_taken_with_a_warning` tylko po porównaniu z `master`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-watch-keys-prompt.ps1`, to samo dla `tools/check-dpad-verdict.ps1`, `tools/check-dpad-title-steps.ps1`, `tools/check-dpad-login-step.ps1` -- expected: każdy kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `tools/check-run-entries.ps1`, oba także w `pwsh -NoProfile -File`, oraz `tools/run-all-check-selftests.ps1` w 5.1 i w pwsh 7 -- expected: każdy kod 0 (merge checks dla `tools/`).
- `git diff --stat ffce0cc438f1a73715d75fb84f3ca8f0cc38e29b` -- expected: tylko pliki z Tasks i ten plan, bez pełnych przepisań (CRLF).

**E2E (fp-e2e stage):**
- Na bieżącej maszynie po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (krok 14c z D8), `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (krok 5: `--smoke netflix` na kopii profilu). Oczekiwane: kod 0 albo tylko czerwony krok z D9; `VERDICT` i katalog dowodów w planie.
- W dowodach kontroli D-pada część f (trzymane →): `pageActionDelivered` ma `repeat: true` dla powtórzeń i `false` dla pierwszego naciśnięcia.
- OK na `control-next` i prawdziwy pilot: nie dotyczy na żywo (inny odcinek na koncie, Notes epiki 2026-11-27); Vitest to sprawdza, a pilot idzie do zbiorczego odbioru na UM760.

## Auto Run Result

Status: built

### Etap planu

Etap: plan (Plan 13.6), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: high` jak we wpisie (kontrakt Core, nowy moduł drivera, łańcuch W6, krok 14c żywej kontroli). Bramka READY FOR DEVELOPMENT: po jednej naprawie (klawisz w czasie oczekiwania na pasek po ↓: wiersz macierzy, D3, D7) przeszła. Decyzje (auto): D1 zakres OK i strzałek (OK na `control-audio-subtitle` otwiera panel 12.9, głośność, odcinki, prędkość `none`), D2 Back w panelu stawia ring na przycisku paska, D3–D5 stan, czasy, ruch i miejsce kontrolki, D6 `repeat` wymagane i pole `repeat` w logu `pageActionDelivered`, D8 krok 14c przez pasek, D9 znane czerwone kroki (DW-156, DW-255). Ostrzeżenie `oversized`: macierz ma 21 wierszy, zmiana obejmuje Core, PageRuntime, driver, kontrolę i dokumenty. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.6` bez folderu dał „no active initiative”; z folderem epiki i `id` 6 przeszedł. Żywe bramki raz w etapie dev według briefu, mimo kroku dołączonego skilla, który zostawia je etapowi E2E (jak w 13.5).

### Etap dev (Dev 13.6)

Etap: dev i przegląd (4 lensy, `thorough`, przypięte w briefie), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: pasek kontrolek z ringiem zbudowany we wszystkich warstwach (Core `repeat`, PageRuntime, driver Netflixa z `watch-bar-controller.ts`, krok 14c kontroli D-pada, dokumenty). Status `built`.
Przegląd: 32 uwagi (high 0, medium 2 w jednym wpisie, low 24, false 6). Poprawione (patch): test `BrowserHost` z `Repeat: true`, test sond `ringUia` i `barShown`, test `giveUpOpening` przy OK poza paskiem, Back z nakładką, brak ruchu przy `repeat`, problem „guard state could not be read” po drugim Back, przypadek self-testu `bar-ring-stays-after-stop`, literówki i formatowanie. Odrzucone z powodem w `## Review Triage Log`. Wpisów odroczonych (`deferred`): 0. `followup_review_recommended: false` (żaden poprawiony wpis `high`, jeden `medium`).
Weryfikacja po poprawkach: `dotnet test` 5444 zaliczone, 0 błędów, 1 pominięty; `web`: `npm run contracts`, `npm run typecheck` kod 0, `npm test` 55 plików, 2202 testy; `tools/run-all-check-selftests.ps1` PASS (24 × 2 edycje); żywe bramki: D-pad przebieg 1 PASS (przed poprawkami przeglądu, `...064812`), pauza PASS (`netflix-pause-evidence-20261128-065835`), `check-smoke.ps1` PASS (`smoke-evidence-20261128-070822`); po poprawkach przeglądu D-pad: przebieg 2 czerwony w 14c (`watch-keys-bar-hold`, odczyt za późno, naprawione w Plan Change Log), przebieg 3 czerwony w kroku 16 (`unexpected log warn: inputHookReregistered`, jednorazowy ostrzegawczy wpis watchdogu hooka wejścia 11.15, niezwiązany z paskiem; kroki 14 i 15 przeszły), przebieg 4 PASS, kod 0 (`netflix-dpad-evidence-20261128-084753`: ring `control-play-pause-play` po ↓, → `control-volume-high`, 4 s po klawiszu ten sam ring i pasek, ← z powrotem, → do `control-audio-subtitle`, OK otwiera panel, Back zamyka go i stawia ring na przycisku, drugi Back chowa ring, `handled` true, 0 `pageScreen`).
Pauza i smoke nie biegły po poprawkach przeglądu (zmieniły się tylko `onBack` z nakładką i brak ruchu przy `repeat`); ich drugi przebieg należy do weryfikacji.
Ryzyka: `inputHookReregistered` w kroku 16 (jeden przebieg z czterech) do obserwacji w weryfikacji; OK na głośności, odcinkach i prędkości to `none` do wpisów 13.7–13.8 (DW-198 `Update`); `onPause` nie zdejmuje jeszcze ringu paska (wpis 13.9, ring schodzi sam po 6 s).

## Verification checks

Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md). HEAD: `c372bafb7727941cf42cddacf7c22d2d065d8ac7`. Czas: 2026-11-28, 10:17–10:55. Weryfikacja 13.6 (Verification), próba 1. Aplikacja zbudowana z HEAD (`dotnet publish ... -c Release -r win-x64 --self-contained true`).

| Wpis `verify` / kryterium | Polecenie lub działanie | Wynik | Dowód |
|---|---|---|---|
| `npm run contracts`, `typecheck`, `npm test` | w `web/` | pass | kod 0 każde; Vitest 55 plików, 2202 testy, 0 błędów (`watch-bar.test.ts` 40 testów) |
| Przypadki wierszy macierzy w `watch-bar.test.ts` i `repeat` w `runtime.test.ts` | Vitest | pass | 40 testów paska zielone; `runtime.test.ts` ma przypadki `repeat` |
| AC3: mutacja gałęzi paska | zakomentowane l. 577–578 `driver.ts` (`barAction` i `showBar` w `onAction`), `vitest run watch-bar.test.ts` | pass | 31 FAIL z 40; po cofnięciu 40 PASS; drzewo czyste (`git status`) |
| `dotnet test MediaStation.slnx` | pełny przebieg ×3 | pass (uwaga) | przebieg 1: kod 2, 1 błąd w `MediaStation.App.Tests` (nazwy testu nie zapisałem); `dotnet test --project tests/MediaStation.App.Tests` 0 błędów; przebieg 3 pełny: kod 0, 5444 testów, 5443 zaliczone, 1 pominięty (DW-301), 0 błędów. Błąd z przebiegu 1 się nie powtórzył; nie porównywałem z `master`, więc nie nazywam go DW-348 (guess: flake DW-348) |
| `check-watch-keys-prompt`, `check-dpad-verdict`, `check-dpad-title-steps`, `check-dpad-login-step` | `powershell -NoProfile -ExecutionPolicy Bypass -File` | pass | kod 0 każdy |
| `check-checks-module`, `check-run-entries` | 5.1 i `pwsh -NoProfile -File` | pass | kod 0 w obu edycjach |
| `run-all-check-selftests.ps1` | 5.1 | pass | `SELFTESTS PASS: 24 checks x 2 editions (5.1 i 7), 604.4 s, 0 failed runs` |
| AC `git diff --stat ffce0cc` | czytanie | pass | 51 plików, 2203 wstawień, 507 usunięć; tylko pliki z Tasks, plan i dwa dokumenty; bez `runtime/focus.ts` i `config\`; brak pełnych przepisań (CRLF) |
| Żywo: `tools/check-netflix-dpad.ps1` (krok 14, 14c z D8) | po publish z HEAD | pass | kod 0, `VERDICT PASS`, bez znanego czerwonego kroku; dowody `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-dpad-evidence-20261128-093856`. `watch-keys-bar`: ↓ `ringUia` `control-play-pause-play`, 1 ring, `paused`/`t` bez zmian; → `control-volume-high`; `hold` (4 s) ten sam ring i `barShown` true; ← z powrotem na play/pauzie; → do `control-audio-subtitle`. `watch-keys-panel-open`/`-walk`; `watch-keys-panel-back`: `handled` true, `ringUia` `control-audio-subtitle`, `insetRings` 0, `screens` 0, `panelStopped` 0, `nextStopped` 0; `watch-keys-bar-back`: `handled` true, 0 ringów, `screens` 0, `paused` i `t` bez zmian, `nextStopped` 0. Zrzut `watch-bar.png` obejrzany: ring na przycisku play, pasek widoczny |
| Żywo: `repeat` w logu `pageActionDelivered` | log aplikacji `mediastation-2026-11-28.jsonl`, okno 09:4x | pass | 25 wpisów `"repeat":true` (trzymane →) i 93 `"repeat":false` |
| Żywo: `tools/check-netflix-pause.ps1` | po D-padzie | pass | kod 0, `VERDICT PASS`, `netflix-pause-evidence-20261128-094446`; krok 8e zielony za pierwszym razem |
| Żywo: `--smoke netflix` (`tools/check-smoke.ps1`) | po pauzie | pass | kod 0, `VERDICT PASS`, `smoke-evidence-20261128-095011` |
| OK na `control-next` i prawdziwy pilot | — | not-applicable | inny odcinek na koncie (Notes epiki 2026-11-27); Vitest sprawdza klik, pilot idzie do zbiorczego odbioru na UM760 |

Uwagi: `inputHookReregistered` z kroku 16 (ryzyko z dev) nie wystąpiło w tym przebiegu D-pada. Żadnego kliku na `control-next` ani pozycji panelu odcinków. Nie zmieniałem kodu, testów ani skryptów.

Verification verdict: pass
