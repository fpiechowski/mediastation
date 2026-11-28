---
title: 'Na watch nakładka przerywająca ma pierwszeństwo przed przyciskiem pominięcia: OK i ring należą do nakładki (DW-219, EXPERIENCE W6)'
type: 'bugfix'
ticket: '5'
created: '2026-11-28'
status: 'built'
baseline_revision: 'e9998d21251dad1e930da531cfe8cf1de2dae348'
route: 'full'
route_source: 'pinned'
risk: 'medium'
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

Etap dev (Dev 13.5), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). `baseline_revision` zostaje `e9998d2` z planu (HEAD przy starcie etapu: `33933f7`, commit planu).

1. `driver.ts` (`onAction`, gałąź `watch`): po `panelAction` jedno `before = focus.current()`, potem `syncOverlay`; przy nakładce gałąź bez zmian treści (`ring` / `overlay` / ruch), bez nakładki `syncPrompt` i OK klika przycisk; `ringResult(focus, before)` przy klawiszu bez kanału odtwarzacza (D2). `onTick`: `syncPanel`, potem `syncOverlay` tylko gdy `soleTargets === null`, a `syncPrompt` tylko bez pokazanej nakładki. Przy `limit`/`error` `syncPrompt` biegnie dalej jak przed zmianą (ring na przycisku w tiku, OK na głównej akcji błędu przez `soleTargets`, test z przyciskiem w `WATCH_VIEW`). Nagłówek pliku i komentarze opisują łańcuch W6. `watch-dom.ts`, `watch-panel-controller.ts`, kontrakty, `src/` bez zmian.
2. Testy: `watch-interrupt.test.ts` (`describe('pierwszeństwo (W6, DW-219)')`: 2 nakładki × 2 przyciski × tik, OK, ←/→, klawisz przed tikiem; ↓ z `control-audio-subtitle`; nakładka po przycisku; nakładka znika (tik i klawisz przed tikiem); sam przycisk R5; fałszywa nakładka D1 i jej zniknięcie; przycisk znika przy nakładce; `limit`/`error` z przyciskiem pominięcia). `press` w tym pliku zwraca teraz cel `actionResult`. `watch-panel.test.ts` (`W6: precedence`): panel, przycisk i nakładka.
3. Wynik fałszywej nakładki (D1): obcy przycisk bez `data-uia` obok przycisku pominięcia dostaje ring i OK (wynik `overlay`), ←/→ stoją (`none`), przycisk bez kliku; po zniknięciu obcego ring wraca na przycisk, OK klika przycisk (`prompt`).
4. AC 2 (cofnięcie do kolejności 7.14): `driver.ts` z `HEAD` daje 24 testy FAIL (wszystkie nowe przypadki „oba naraz”, tik, nakładka po przycisku, fałszywa nakładka, przypadek panelu); po przywróceniu zmiany PASS.
5. Dokumenty: AD-6 (zdanie „Stan kodu”, odwołanie „po wpisie 13.5”, reguła przycisków „bez nakładki”), EXPERIENCE (W6 i komórka tabeli), `deferred-work.md` (DW-219 `done 2026-11-28` z `resolution`, DW-134 `Update` i nowy właściciel). CRLF zachowane (`git diff --stat` tylko zmienione linie).
6. Żywe bramki (etap dev, raz, decyzja briefu), po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, na UM760:
   - `tools/check-netflix-dpad.ps1`: kod 0, VERDICT PASS, krok 14 bez czerwonego (DW-156 się nie powtórzył); dowody `%LOCALAPPDATA%\MediaStation\logs
etflix-dpad-evidence-20261128-045411`.
   - `tools/check-netflix-pause.ps1`: kod 0, VERDICT PASS (krok 8e bez `none in 40 s`, DW-255 się nie powtórzył); dowody `...
etflix-pause-evidence-20261128-045928`.
   - `tools/check-smoke.ps1` (`--smoke netflix` na kopii profilu, 2 przebiegi): kod 0, VERDICT PASS; dowody `...\smoke-evidence-20261128-050455`.
   Prawdziwa nakładka z przyciskiem pominięcia: nie dotyczy (nie da się jej wywołać na koncie); obserwacja idzie do zbiorczego odbioru MVP na UM760 (DW-134).
7. Weryfikacja w `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` (54 pliki, 2154 testy) kod 0. `dotnet test` nie dotyczy (kontrakty i `src/` bez zmian).

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 21 findings — high 0, medium 0, low 13, false 8, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind 1: kolejność panel/nakładka w `onAction` (panel przed nakładką) kłóci się z „nakładka, panel” w AD-6 — `panelAction` przy pokazanej nakładce zamyka panel i zwraca `null`, więc skutek to nakładka pierwsza (Code Map planu; test `watch-panel.test.ts` „an overlay before the tick”).
  - `[false]` `[reject]` Blind 2: brak testu klawisza przed tikiem z panelem i nową nakładką — istnieje (`watch-panel.test.ts`, „an overlay before the tick: the key closes the panel and goes to the overlay”); przycisk nie zmienia ścieżki, bo `panelAction` idzie pierwsza.
  - `[false]` `[reject]` Blind 3: ↓ przed tikiem przy nakładce otworzy panel — `panelAction` czyta nakładkę na żywo (`overlayButtons`), nie z tiku, i przy nakładce nie otwiera panelu.
  - `[low]` `[reject]` Blind 4: fałszywa nakładka zabiera OK przyciskowi pominięcia, bez DW ani zawężenia heurystyki — to decyzja D1 (auto) planu, ryzyko nazwane w DW-219 (niskie); `watch-credits-seamless-button` jest w `CHROME`, więc nie jest nakładką. Zawężenie heurystyki wymaga pomiaru, którego nie ma.
  - `[low]` `[reject]` Blind 5: „Zmierzone na żywo” w regule przycisków AD-6 może mylić — zdanie opisuje pomiar 2026-11-01 (przycisk następnego odcinka), nie nowe pierwszeństwo; kosmetyka.
  - `[low]` `[patch]` Blind 6: reguła przycisków w AD-6 mówi „ring staje na przycisku bez klawisza” bez wyjątku na nakładkę — poprawione: „Bez nakładki ring staje na przycisku … (przy nakładce ring i OK należą do niej, W6)”.
  - `[low]` `[patch]` Blind 7: pomocnik `press` czyta `sent.at(-1)` — poprawione razem z Edge 4: odpowiedź `actionResult` szukana po `id` akcji.
  - `[low]` `[patch]` Blind 8: nowe komentarze nagłówka `driver.ts` i nazwy testów oraz JSDoc w `watch-interrupt.test.ts` po polsku, a kod i komentarze mają być po angielsku — poprawione: nagłówek (3 zmienione linie na 4), nazwy `it`, komentarze i JSDoc pomocników po angielsku; nazwy ekranów z UI Netflixa zostają.
  - `[low]` `[reject]` Blind 9: „pada 24 testy” w resolution DW-219 to kruchy dowód — liczba to zapis z przebiegu 2026-11-28 z datą i miejscem w Implementation Notes planu; wpis rejestru nie ma być stale sprawdzany.
  - `[false]` `[reject]` Blind 10: Dev zmienił AD-6, a wpis z 2026-11-27 przypisywał to Winstonowi — zadanie planu 13.5 każe zmienić zdanie AD-6 razem z kodem (DW-219), a bilet 13.3 poprawił już inne zdania; to własność ticketu, nie wyjątek.
  - `[false]` `[reject]` Blind 11: nieaktualne zdania w DW-134 — `Update` to dziennik z datami; nowy `Update` 2026-11-28 mówi, że kod ma już kolejność W6.
  - `[low]` `[reject]` Edge 1: nakładka znika między tikami, przycisk został, OK klika przycisk w tym samym klawiszu — zamierzone: macierz planu („Nakładka znika … OK klika przycisk (R5)”) i zasada 7.14 „stan czytany przy klawiszu”; test w pliku to zapisuje. Przypadek wymaga, by nakładka zniknęła sama w okienku 250 ms.
  - `[low]` `[reject]` Edge 2: obcy przycisk w `WATCH_VIEW` bierze ring i OK przyciskowi — D1 planu, jak Blind 4.
  - `[false]` `[reject]` Edge 3: `promptRing` zostaje na starym przycisku podczas nakładki — przeanalizowano: `syncPrompt` zdejmuje ring tylko gdy `focus.current() === promptRing`, a przy nakładce ring stoi na nakładce; po jej zniknięciu `syncOverlay` zdejmuje ring, a `syncPrompt` ustawia `promptRing` od nowa. Brak skutku.
  - `[low]` `[patch]` Edge 4: `press` w teście czyta ostatnią wiadomość, nie odpowiedź na swoją akcję — poprawione: wyszukanie `actionResult` po `id` (wspólna naprawa z Blind 7).
  - `[low]` `[patch]` Gap: brak testu „ring na przycisku, nakładka się pokazuje, klawisz przed tikiem” (`before` jest przyciskiem, pierwsze OK tylko stawia ring) — poprawione: test „overlay shows with the ring on the prompt, key before the tick …” w `watch-interrupt.test.ts`.
  - `[low]` `[reject]` Gap, inne 1: komentarz przy gałęzi nakładki opisuje tylko `before === null` — komentarz mówi „klawisz spoza nich tylko stawia ring”, co obejmuje też ring na przycisku; kosmetyka.
  - `[false]` `[reject]` Gap, inne 2: `promptRing` nieaktualne przy nakładce, brak testu „oba znikają” — jak Edge 3, bez skutku (`focus.current()` jest wtedy `null`).
  - `[low]` `[reject]` Intent 1: nakładka w testach jest syntetyczna, a prawdziwych struktur nikt nie zmierzył — znane (7.28, D1), plan zapisuje „nie dotyczy” i obserwację w zbiorczym odbiorze MVP na UM760 (DW-134).
  - `[false]` `[reject]` Intent 2: test ↓ asertuje `none`, a nie chodzenie po przyciskach — macierz wymaga „ruch po nakładce, 0 klików, panel się nie otwiera”; nakładka z jednym rzędem nie ma gdzie iść w dół, a ruch po przyciskach pokrywa test ←/→.
  - `[low]` `[reject]` Intent 3: zmiana zwracanej wartości `press` i jednej asercji (`'handled'` → `'overlay'`) w istniejącym teście — celowa, `'handled'` było wartością koperty, a nie celu; test sprawdza teraz właściwą powierzchnię (`actionResult`).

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

Status: built
Etap: dev (Dev 13.5), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Przegląd `thorough`, 4 soczewki (blind-hunter, edge-case-hunter, verification-gap, intent-alignment), `review_loop_iteration` 0.
Zmiana: w gałęzi `watch` drivera Netflixa `onAction` i `onTick` sprawdzają nakładkę przed przyciskiem pominięcia (łańcuch W6: `limit`/`error`, panel, nakładka, przycisk, klawisze odtwarzacza); bez nakładki R5 jak dotąd; fałszywa nakładka (D1) bierze ring i OK. Dokumenty i rejestr: AD-6, EXPERIENCE W6, DW-219 `done 2026-11-28`, DW-134 `Update` i nowy właściciel.
Pliki: `web/page/drivers/netflix/driver.ts` (kolejność, nagłówek), `watch-interrupt.test.ts` (macierz W6, `press` zwraca cel `actionResult`), `watch-panel.test.ts` (panel, przycisk i nakładka), `architecture-mediastation.md` (zdanie „Stan kodu”, reguła przycisków), `EXPERIENCE.md` (W6, tabela), `deferred-work.md` (DW-219, DW-134), ten plan.
Przegląd: 21 findings: high 0, medium 0, low 13, false 8. Poprawki (patch): 5 findings w 4 wpisach, wszystkie low (język komentarzy i nazw testów, `press` po `id`, test klawisza przed tikiem z ringiem na przycisku, zdanie w regule przycisków AD-6). Odroczone: 0. Odrzucone z powodem w Review Triage Log: 16 (zamierzona D1 i R5 przy zniknięciu nakładki, komentarze, wpisy dziennika DW).
Follow-up review recommended: `false` (poprawki tylko low, żadna high ani dwie medium).
Weryfikacja (UM760): `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/` kod 0 (54 pliki, 2155 testów po poprawkach); cofnięcie `driver.ts` do `HEAD` daje 24 FAIL, po przywróceniu PASS; żywe bramki (przed poprawkami przeglądu, które nie zmieniły kodu produktu poza komentarzami): `check-netflix-dpad.ps1` kod 0, `check-netflix-pause.ps1` kod 0, `check-smoke.ps1` kod 0, bez czerwonych kroków D3 (szczegóły i katalogi dowodów w Implementation Notes 6). `dotnet test` nie dotyczy.
Ryzyka resztkowe: prawdziwa nakładka razem z przyciskiem pominięcia nie była widziana na koncie (nie da się jej wywołać); obserwacja w zbiorczym odbiorze MVP na UM760 (DW-134). Fałszywa nakładka (obcy przycisk obok przycisku) zabiera OK przyciskowi pominięcia (D1, DW-219: ryzyko niskie); pasek kontrolek (W6) dopisuje wpis 13.6.

### Etap planu

Etap: plan (Plan 13.5), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` (`pinned`), `risk: medium` jak we wpisie (bez podniesienia: jedna zmiana kolejności w `driver.ts`, kontrakty bez zmian). Bramka READY FOR DEVELOPMENT: po jednej naprawie (ścieżka pliku w zadaniu żywych bramek, AC dla dokumentów i rejestru) przeszła. Decyzje (auto): D1 fałszywa nakładka zabiera ring i OK (heurystyka bez zmian), D3 znane czerwone kroki bramek (DW-156, DW-255), żywe bramki raz w etapie dev według briefu i ponownie w E2E. Ostrzeżenie `oversized`: macierz W6 ma 11 wierszy. Render skilla: `render_skill.py` dał `[WinError 5]`, `tools/render-skill-retry.py` przeszedł (AGENTS.md). `tickets.py find 13.5` bez folderu dał „no active initiative”; z folderem inicjatywy przeszedł.

## Verification checks

Etap: weryfikacja (Verification 13.5), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md). HEAD: `11daa91e45ecd3ca7c24e1eac22c19b7ca601813`. Czas: 2026-11-28, ok. 06:10–06:35 czasu lokalnego (logi narzędzi pokazują 05:xx, to ich zegar).

| # | Scenariusz (`verify` wpisu 5 / kryterium planu) | Polecenie lub działanie | Wynik | Dowód |
|---|---|---|---|---|
| 1 | `npm run contracts`, `npm run typecheck`, `npm test` (AC 1) | `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test` w `web/` z HEAD | pass | kody 0; `npm test`: 54 pliki, 2155 testów PASS |
| 2 | Nakładka i przycisk naraz: tik, OK, ←/→, klawisz przed tikiem (macierz) | `vitest run` (verbose) `watch-interrupt.test.ts`, czytane przypadki `pierwszeństwo (W6, DW-219)` | pass | 2 nakładki × 2 przyciski × (tik, OK, ←/→, klawisz przed tikiem) PASS; asercje: ring na głównej akcji, 1 klik w nią, 0 w przycisk, 0 `trustedKey`, wynik `overlay`/`ring` |
| 3 | ↓ przy nakładce: ruch po nakładce, bez kliku `control-audio-subtitle`, panel się nie otwiera | te same testy (2 przypadki z `watch-skip-intro`) | pass | PASS; test asertuje wynik `none`, 0 klików, brak panelu (nakładka z jednym rzędem, ruch po przyciskach pokrywa test ←/→) |
| 4 | Nakładka po przycisku, nakładka znika, sam przycisk (R5), fałszywa nakładka D1 | te same testy + `watch-prompts.test.ts` (R5 bez zmian) | pass | wszystkie PASS; `watch-prompts.test.ts` zielony bez zmian; fałszywa nakładka: ring i OK na obcym przycisku, po zniknięciu ring na przycisku |
| 5 | Nakładka przy otwartym panelu zamyka panel (W6) | `watch-panel.test.ts`, `W6: precedence` (przypadek panel, przycisk, nakładka) | pass | PASS (cały plik, 55 testów) |
| 6 | `limit`/`error` z przyciskiem w `WATCH_VIEW` | `watch-prompts.test.ts`, grupa „`limit` i `error` z przyciskiem w `WATCH_VIEW`” | pass | 3 przypadki PASS: ring i OK na głównej akcji błędu |
| 7 | AC 2: powrót do kolejności 7.14 daje FAIL | `git checkout e9998d2 -- web/page/drivers/netflix/driver.ts`, `vitest run page/drivers/netflix`, potem `git checkout HEAD -- ...` | pass | z bazą: 25 FAIL (24 w `watch-interrupt.test.ts`, 1 w `watch-panel.test.ts`); po przywróceniu 1220/1220 PASS; `git status` czysty |
| 8 | AC 3: lista plików diffu | `git diff --stat e9998d2`, `--numstat` | pass | 7 plików (AD-6, DW, plan, EXPERIENCE, `driver.ts`, 2 testy); brak `watch-dom.ts`, `watch-panel-controller.ts`, `contracts/`, `src/`; liczby linii tylko zmienione (CRLF) |
| 9 | AC 4: DW-219 `done`, DW-134 `Update`, AD-6 i W6 | czytanie dodanych linii diffu i wpisu DW-219 | pass | DW-219 `status: done 2026-11-28` + `resolution`; DW-134 `Update 2026-11-28 (auto), Dev 13.5` z nowym właścicielem; AD-6 „Stan kodu (wpis 13.5, DW-219)” i EXPERIENCE W6 opisują kolejność W6, żadne nie mówi, że przycisk ma pierwszeństwo |
| 10 | Bramka `tools/check-netflix-dpad.ps1` | po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (kod 0) | pass | kod 0, VERDICT PASS (krok 14 bez czerwonego); `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261128-051230` |
| 11 | Bramka `tools/check-netflix-pause.ps1` | przebieg 1 i przebieg 2 (jeden powtórzony) | pass (po jednym powtórzeniu) | przebieg 1: kod 1, VERDICT FAIL (5 problemów), dowody `netflix-pause-evidence-20261128-051752`; wszystkie z jednego łańcucha: krok 8e `page-error-hidden`, `no video to resume 20 s after the return, none in 40 s (video False, readyState none, paused none, onWatch True, view True, ...)` = znany podpis DW-255, a pozostałe cztery to jego skutki (`page error, foreground: no video`, `page error, guard`, `run aborted: page-error-hidden`, `restore (finally)`: brak wideo, więc brak seeka). Przebieg 2: kod 0, VERDICT PASS, `netflix-pause-evidence-20261128-052234`, krok 8e zielony |
| 12 | Bramka `tools/check-smoke.ps1` (`--smoke netflix`, kopia profilu) | jeden przebieg | pass | kod 0, VERDICT PASS (2 przebiegi na żywo), `smoke-evidence-20261128-052805` |
| 13 | Prawdziwa nakładka razem z przyciskiem pominięcia na koncie | brak | not-applicable | nie da się jej wywołać na koncie bez długiego oglądania i innego odcinka (Notes epiki 2026-11-27); obserwacja idzie do zbiorczego odbioru MVP na UM760 (DW-134) |
| 14 | `dotnet test` | brak | not-applicable | kontrakty i `src/` bez zmian |

Uwagi:
- Przebieg 1 kontroli pauzy: krok 8e wrócił czerwony, więc DW-255 dostaje trzecią obserwację (dwa czerwone, dwa zielone przebiegi z 8.9 i 8.11 plus ten i przebieg dev). Kontrola nie przywróciła wtedy pozycji (`restore`: `sought false`, pozycja startowa 267,18 s, tytuł 1 z `progress-card`); przebieg 2 przeszedł cały, łącznie z przywróceniem, i dalej to ostatni stan konta. Pozycja tytułu na koncie mogła się przez przebieg 1 różnić o kilka sekund od startowej (ok. 3 s), a przebieg 2 zapisał nowy punkt startowy. Wpływu na konto poza tym nie ma.
- Przebieg 1 jest czerwonym krokiem 8e z D3 (`none in 40 s`, DW-255); przebieg 2 dowodzi, że zmiana go nie powoduje. Nie traktuję tego jako `fail` zmiany.

Verification verdict: pass