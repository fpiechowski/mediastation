---
title: 'Na watch nakładka przerywająca ma pierwszeństwo przed przyciskiem pominięcia: OK i ring należą do nakładki (DW-219, EXPERIENCE W6)'
type: 'bugfix'
ticket: '5'
created: '2026-11-28'
status: 'ready-for-dev'
baseline_revision: 'e9998d21251dad1e930da531cfe8cf1de2dae348'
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

**Problem:** W gałęzi `watch` drivera Netflixa `syncPrompt` idzie przed `syncOverlay` (kolejność ze story 7.14). Przy nakładce przerywającej i przycisku pominięcia naraz OK klika przycisk, a ←/→ przewijają film. EXPERIENCE W6 i AD-6 „Pierwszeństwo (W6)” wymagają odwrotnie: ring i OK należą do nakładki (DW-219).

**Approach:** W `onAction` i w `onTick` driver sprawdza nakładkę przed przyciskiem pominięcia. Gdy nakładki nie ma, R5 działa jak dotąd. Heurystyka nakładki zostaje bez zmian. Testy Vitest na fixture'ach dowodzą łańcucha nakładka > panel > przycisk pominięcia > oglądanie. Zdanie „Stan kodu” w AD-6 i w EXPERIENCE dostaje nowy stan, a DW-219 dostaje `status: done`.

## Boundaries & Constraints

**Always:**
- Kolejność w gałęzi `watch` (`onAction` i `onTick`): `soleTargets` (`limit`, `error`), panel (`panelAction`, `syncPanel`), nakładka, przycisk pominięcia, klawisze odtwarzacza. Pasek kontrolek jeszcze nie istnieje: wstawia go wpis 13.6 między panel a przycisk.
- Przy nakładce `syncPrompt` nie stawia ringu na przycisku. Ring na przycisku wraca dopiero wtedy, gdy nakładka zniknie, a przycisk jest dalej widoczny.
- R5 bez nakładki bez zmian: OK klika przycisk, ←/→ to `ArrowLeft`/`ArrowRight`, ↑ nic, ↓ jak dziś (panel, W1).
- `actionResult` bez nowych wartości: `overlay`, `prompt`, `ring`, `none`, `player`, `panel`. Kontrakty bez zmian.
- Zachowaj CRLF we wszystkich zmienianych plikach (`git diff --stat` pokazuje tylko zmienione linie). Commit po ścieżkach, po angielsku. Komentarze w kodzie po angielsku.
- Żywe przebiegi tylko z granicami konta epiki (Notes 2026-11-27): kopia profilu albo kafelek kontroli na cdpPort 9230, tylko tytuł z `progress-card`, pauza i powrót pozycji na końcu.

**Never:**
- Nie zmieniaj `overlayButtons`, `CHROME`, `PROMPTS`, `OVERLAY_MAIN` w `watch-dom.ts` (heurystyka nakładki zostaje, Design Notes D1).
- Nie zmieniaj `onBack`, `onPause`, `watch-panel-controller.ts`, kontraktów (`contracts/`), Core ani `src/`.
- Nie dodawaj paska kontrolek, `repeat` ani nowego `actionResult` (wpisy 13.6–13.9).
- Nie klikaj na żywo kontrolki następnego odcinka ani pozycji panelu odcinków. Nie dotykaj `config\` użytkownika, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów, release'ów. Nie ustawiaj `hitl`.

## I/O & Edge-Case Matrix

„Nakładka” to pokazane przyciski spoza `CHROME` w `WATCH_VIEW`; „przycisk” to `player-skip-*` albo `next-episode-seamless-button*`.

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Oba naraz, tik | nakładka i przycisk widoczne, ring brak | po tiku ring na głównej akcji nakładki, przycisk bez ringu | No error expected |
| Oba naraz, OK | ring na głównej akcji | 1 klik w nią, 0 klików w przycisk, 0 `trustedKey`, wynik `overlay` | — |
| Oba naraz, ←/→ | ring na nakładce | ring po przyciskach nakładki, na brzegu stoi; 0 `trustedKey` | — |
| Oba naraz, ↓ | `watch-skip-intro.html` z `control-audio-subtitle` | ruch po nakładce, 0 klików w `control-audio-subtitle`, panel się nie otwiera | — |
| Klawisz przed tikiem | oba naraz, ring brak, dowolny klawisz | ring na głównej akcji, wynik `ring`, 0 klików, 0 `trustedKey` | — |
| Nakładka po przycisku | ring na przycisku, potem nakładka | po tiku ring na głównej akcji nakładki | — |
| Nakładka znika | ring na nakładce, przycisk dalej widoczny | po tiku ring na przycisku; OK klika przycisk (R5) | — |
| Sam przycisk | bez nakładki | R5 bez zmian (istniejące testy `watch-prompts.test.ts`) | — |
| Panel, przycisk i nakładka | panel otwarty, przycisk widoczny, nakładka się pokazuje | panel się zamyka (zdarzenia opuszczenia), ring na głównej akcji nakładki, nie na przycisku; panel nie wraca | — |
| Fałszywa nakładka | przycisk i obcy pokazany przycisk w `WATCH_VIEW` (bez `data-uia`) | obcy przycisk to nakładka (D1): ring na nim, OK klika go, przycisk bez kliku; po zniknięciu obcego ring na przycisku | — |
| `limit`/`error` | ekran błędu na `/watch` z przyciskami nakładki i przyciskiem | ring i OK na głównej akcji błędu (bez zmian) | — |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md).

- `web/page/drivers/netflix/driver.ts` (CRLF) -- jedyny plik kodu produktu. Nagłówek l. 6–8 (opis przycisku i nakładki: dopisz pierwszeństwo nakładki). `syncPrompt` l. 385, `syncOverlay` l. 399, `ringResult` l. 255 (ring zmieniony → `ring`). `onAction`, gałąź `watch` l. 548–589: dziś `beforePrompt` l. 555, `syncPrompt` l. 557, OK na przycisku l. 558–561, nakładka tylko przy `prompt === null` l. 562–575. Zamień kolejność: jedno `before = focus.current()` przed `syncOverlay`; przy nakładce gałąź z l. 565–574 bez zmian treści; bez nakładki `syncPrompt` i OK na przycisku; dalej wideo i `WATCH_KEYS` z `ringResult(focus, before)`. `onTick` l. 700–711: `syncPanel`, potem nakładka (tylko przy `soleTargets === null`), a `syncPrompt` tylko bez pokazanej nakładki. Komentarze l. 551, 554, 703 do nowej kolejności.
- `web/page/drivers/netflix/watch-panel-controller.ts` -- tylko czytać: `panelAction` l. 255 już zamyka panel przy nakładce i nie otwiera go na ↓ przy nakładce; `syncPanel` l. 276 zamyka panel przy nakładce.
- `web/page/drivers/netflix/watch-dom.ts` -- tylko czytać: `PROMPTS` l. 11 jest w `CHROME` l. 16, więc przycisk nigdy nie jest nakładką.
- `web/page/drivers/netflix/watch-interrupt.test.ts` (CRLF) -- `describe('pierwszeństwo')` l. 509: test l. 510 i l. 527 opisują 7.14; zastąp je. Pomocniki: `plainButton` l. 148, `startOn`, `press`, `tick`, `ringed`, `trusted`, `clicks`. Fixture'y: `watch-still-watching.html`, `watch-series-end.html`, `watch-skip-intro.html`, `watch-next-episode.html`.
- `web/page/drivers/netflix/watch-panel.test.ts` (CRLF) -- `describe('W6: precedence')` l. 611 (pomocnik `overlay()` l. 612, `startInPanel`, `LEAVE`, `CLOSE_MS`): dopisz przypadek panelu, przycisku i nakładki.
- `web/page/drivers/netflix/watch-prompts.test.ts` -- R5 (l. 224 OK, l. 364 strzałki): bez zmian, musi zostać zielony.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (CRLF) -- l. 233 zdanie „Stan kodu: …” w „Pierwszeństwo (W6)”; l. 217 „ze stanem kodu do wpisu 13.5”.
- `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` (CRLF) -- l. 226 ostatnie zdanie W6 („Driver od story 7.14 …”); l. 450 komórka „Dziś driver daje przycisk przed nakładką (od 7.14) …”.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (CRLF) -- DW-219 l. 2294–2302, DW-134 l. 1330–1340.
- Świeży worktree: `web/node_modules` nie istnieje, więc najpierw `npm ci` w `web/`.

## Tasks & Acceptance

**Execution:**
- [ ] `web/page/drivers/netflix/driver.ts` -- kolejność nakładka przed przyciskiem w `onAction` i `onTick` według Code Map; nagłówek i komentarze opisują łańcuch W6 -- DW-219.
- [ ] `web/page/drivers/netflix/watch-interrupt.test.ts` -- w `describe('pierwszeństwo')` zastąp testy 7.14 przypadkami macierzy: oba naraz (tik, OK, ←/→, ↓, klawisz przed tikiem) dla `player-skip-intro` i `next-episode-seamless-button-draining`, nakładka po przycisku, nakładka znika przy przycisku, fałszywa nakładka (`plainButton` obok przycisku); test `limit`/`error` l. 541 dostaje widoczny przycisk w `WATCH_VIEW` -- dowód W6 na fixture'ach.
- [ ] `web/page/drivers/netflix/watch-panel.test.ts` -- w `W6: precedence` przypadek: panel otwarty, przycisk widoczny, nakładka się pokazuje → `LEAVE`, ring na `interrupt-autoplay-continue`, panel nie wraca, OK klika główną akcję, nie przycisk -- nakładka zamyka panel (W6).
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- l. 233: „Stan kodu (wpis 13.5, DW-219): nakładka, panel, przycisk pominięcia, oglądanie; wpis 13.6 wstawia pasek między panel a przycisk.”; l. 217: „ze stanem kodu po wpisie 13.5” -- DW-219 każe zmienić zdanie AD-6 razem z kodem.
- [ ] `_bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md` -- l. 226 ostatnie zdanie W6 i l. 450: stan kodu po wpisie 13.5 (driver ma kolejność W6, DW-219 `done`); reguła W6 bez zmian -- opis zgodny z kodem.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-219: `status: done 2026-11-28` i `resolution` (kolejność, testy, wynik fałszywej nakładki D1, maszyna); DW-134: `Update 2026-11-28 (auto), Dev 13.5`: kod ma kolejność W6, obserwacja idzie do zbiorczego odbioru na UM760, nowy właściciel „zbiorczy odbiór MVP na UM760”, bo epic-do-oceny wyszła z MVP -- rejestr.
- [ ] `tools/check-netflix-dpad.ps1`, `tools/check-netflix-pause.ps1`, `tools/check-smoke.ps1` (żywe bramki, etap dev, raz, decyzja briefu) -- po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi uruchom je po kolei, bez zmian w ich kodzie; w Implementation Notes: maszyna, kod wyjścia, katalog dowodów, czerwone kroki z D3. Kod 2: jeden ponowny przebieg; drugi kod 2 idzie do `Open` handoffu.

**Acceptance Criteria:**
- Given gałąź po zmianach, when w `web/` biegną `npm run contracts`, `npm run typecheck`, `npm test`, then każde kończy się kodem 0, a wypis Vitest ma przypadki każdego wiersza macierzy z `watch-interrupt.test.ts` i `watch-panel.test.ts`.
- Given chwilowy powrót do kolejności 7.14 w `onAction` (przycisk przed nakładką), when `npm test`, then przypadki „oba naraz” (OK, ←/→, klawisz przed tikiem) dają FAIL; po cofnięciu wraca PASS. To samo dla `onTick` i przypadku „oba naraz, tik”.
- Given `git diff --stat e9998d21251dad1e930da531cfe8cf1de2dae348`, when czytasz listę plików, then nie ma `watch-dom.ts`, `watch-panel-controller.ts`, `contracts/`, `src/`, a liczby linii pokazują tylko zmienione linie.
- Given gałąź po zmianach, when czytasz DW-219, DW-134, AD-6 „Pierwszeństwo (W6)” i W6, then DW-219 ma `status: done 2026-11-28` z `resolution`, DW-134 ma `Update 2026-11-28 (auto), Dev 13.5` z nowym właścicielem, a żadne zdanie AD-6 ani EXPERIENCE nie mówi, że driver daje dziś przyciskowi pierwszeństwo przed nakładką.
- Given żywy przebieg dev, when kończą się trzy bramki, then każda ma kod 0 albo tylko czerwony krok nazwany w D3 z rekordem w Implementation Notes.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**D1. Fałszywa nakładka (2026-11-28 (auto), Plan 13.5).** Obcy pokazany przycisk w `WATCH_VIEW` obok przycisku pominięcia to nakładka: ring i OK należą do niego, a przycisk nie dostaje kliku. Powód: struktur „Czy nadal oglądasz?” i końca serialu nikt nie zmierzył (7.28), więc driver nie odróżni obcego przycisku od prawdziwej nakładki bez nowego pomiaru. W6 wybiera błąd bezpieczniejszy: przy kolejności 7.14 pierwsze OK pomija czołówkę albo uruchamia inny odcinek na koncie, a przy W6 klika tylko widoczny przycisk z ringiem. Fałszywa nakładka już dziś zabiera OK pauzie, a bramka D-pada (OK → `Space`) tego nie pokazuje, więc na zmierzonym odtwarzaczu takiego przycisku nie ma (DW-219: ryzyko niskie). Test zapisuje ten wynik.

**D2. Kolejność w `onAction`.** Jedno `before` przed `syncOverlay` zachowuje dzisiejszy wynik `ring`/`none`: klawisz, który tylko postawił albo zdjął ring, daje `ring` przez `ringResult`. Przykład:

```ts
const before = focus.current();
const overlay = syncOverlay(document, focus);
if (overlay.length > 0) { /* branch of l. 565–574, unchanged */ }
const prompt = syncPrompt(document, focus);
if (key === 'ok' && prompt !== null) { prompt.click(); return 'prompt'; }
```

**D3. Znane czerwone kroki bramek (AGENTS.md).** Tylko z tym podpisem i z rekordem: krok 14 `tools/check-netflix-dpad.ps1`, problem `watch-keys-paused-left` (DW-156); krok 8e `tools/check-netflix-pause.ps1`, `none in 40 s` ze stanem strony (DW-255). Każdy inny czerwony krok to wynik `fail`. Ekran `limit` daje „nie dotyczy” z powodem.

**D4. Pasek.** Punkty W6 o pasku („kończy ruch paska”, „↓ przy nakładce nie pokazuje paska”) nie mają dziś kodu: ↓ otwiera panel, a `panelAction` przy nakładce go nie otwiera. Pasek i jego miejsce w łańcuchu buduje wpis 13.6.

## Verification

**Commands:**
- `npm ci` w `web/` (świeży worktree) -- expected: kod 0.
- `npm run contracts`, potem `npm run typecheck`, potem `npm test` w `web/` -- expected: każde kod 0.
- `git diff --stat e9998d21251dad1e930da531cfe8cf1de2dae348` -- expected: tylko pliki z Tasks i ten plan, bez pełnych przepisań (CRLF).
- `dotnet test` -- nie dotyczy: kontrakty i `src/` bez zmian (brief: tylko przy zmianie kontraktów).

**E2E (fp-e2e stage):**
- Na bieżącej maszynie po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, po kolei: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1` (krok 5: `--smoke netflix` na kopii profilu). Oczekiwane: kod 0 albo tylko czerwony krok z D3; `VERDICT` i katalog dowodów w planie.
- Prawdziwa nakładka razem z przyciskiem pominięcia: nie dotyczy. Na koncie nie da się jej wywołać bez długiego oglądania i bez innego odcinka (Notes epiki 2026-11-27). Obserwacja idzie do zbiorczego odbioru na UM760 (DW-134).

## Auto Run Result

Status: ready-for-dev
Etap: plan (Plan 13.5), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: medium` jak we wpisie (bez podniesienia: jedna zmiana kolejności w `driver.ts`, kontrakty bez zmian). Bramka READY FOR DEVELOPMENT: po jednej naprawie (ścieżka pliku w zadaniu żywych bramek, AC dla dokumentów i rejestru) przeszła. Decyzje (auto): D1 fałszywa nakładka zabiera ring i OK (heurystyka bez zmian), D3 znane czerwone kroki bramek (DW-156, DW-255), żywe bramki raz w etapie dev według briefu i ponownie w E2E. Ostrzeżenie `oversized`: macierz W6 ma 11 wierszy. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.5` bez folderu dał „no active initiative”; z folderem inicjatywy przeszedł.
