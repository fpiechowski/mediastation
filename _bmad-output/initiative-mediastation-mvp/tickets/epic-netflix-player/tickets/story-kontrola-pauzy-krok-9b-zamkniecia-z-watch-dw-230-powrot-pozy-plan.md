---
title: 'Kontrola pauzy: krok 9b zamknięcia z watch (DW-230), powrót pozycji (DW-165, DW-211, DW-214) i krok 8e (DW-255)'
type: 'bugfix'
ticket: '11'
created: '2026-11-28'
status: 'ready-for-dev'
baseline_revision: 'aefd181f46827e3a6349ef0af96d711406f0f637'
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

**Problem:** Kontrola pauzy (`tools/check-netflix-pause.ps1`) to bramka regresji każdego wpisu tej epiki, a jej krok 9b (zamknięcie z `/watch`) jest znanym czerwonym krokiem bez ustalonej przyczyny (DW-230). Droga powrotna pozycji czeka pełne 10 s po powtórnym seeku na tę samą klatkę kluczową (DW-211). Próbka po pauzie w drodze powrotnej innego odcinka nie jest sprawdzana pod `onWatch` i `view` (DW-214). Krok 8e raz był czerwony bez zapisu, co widziała strona (DW-255).

**Approach:** Krok 9b zapisuje fazy przejścia na `/browse` (pierwszy bajt, `domInteractive`, `nav-home`, `hello`, `closeReady`) i sam nazywa przyczynę czerwieni regułą z Design Notes. Etap dev uruchamia kontrolę na żywo raz, a reguła rozstrzyga: produkt (naprawa w `web/page`), Netflix (znany czerwony krok z wpisem DW-230) albo zielony krok w werdykcie. Droga powrotna dostaje regułę tej samej klatki, próbka innego odcinka regułę `onWatch`/`view`, a `Test-OkResumes` rekord czasu do `video` i stanu strony. Każda reguła ma przypadki `-SelfTest`.

## Boundaries & Constraints

**Always:** Uruchamiaj kontrolę tylko z jej granicami: kopia aplikacji i kopia profilu w katalogu tymczasowym, kafelek 1, tylko tytuł z `progress-card`, pauza i powrót pozycji na końcu. Nie zmieniaj tych granic. Rekordy i problemy mają tylko liczby, stany i miejsce karty: nigdy tytułu, ścieżki `/watch/<id>` ani adresu. Zachowaj CRLF w każdym zmienianym pliku (`git diff --stat` pokazuje tylko zmienione linie). Commituj po ścieżkach. Jedna sesja naraz na żywej maszynie. Werdykt drogi powrotnej zostaje na odczycie `at` po pauzie i `$RestoreSettleMs`, nie na warunku czekania. Ochrona DW-165 zostaje: do 3 seeków, ostatni zawsze na pozycję, `tries` każdego seeka, czas sprzed seeka nie jest lądowaniem pierwszego seeka.

**Never:** Nie dotykaj `config\` użytkownika, prawdziwych `profiles\`, zadań harmonogramu. Bez push, tagów i release'ów. Nie klikaj kontrolki następnego odcinka ani pozycji panelu odcinków. Nie zmieniaj terminu 3 s `prepareClose` (Core, AD-7, AD-14) ani reguły AD-7 „`closeReady` przy pierwszym `screen`”. Nie zmieniaj `web/page`, chyba że reguła DW-230 da `page`. Nie wyłączaj kroku 9b z werdyktu w kodzie kontroli. Nie ustawiaj `hitl`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| 9b zielony | `pageCloseReady` przed 3000 ms od `pagePrepareCloseDelivered` | `cause = ready`, brak linii przyczyny, rekord `move` z fazami | No error expected |
| 9b, serwer | brak `closeReady` w 3000 ms; `firstByteMs` albo `interactiveMs` ≥ 3000 | problemy jak dziś plus `close, watch: cause server (...)` | czerwony; reguła planu: znany czerwony krok DW-230 |
| 9b, render Netflixa | `interactiveMs` < 3000, `memberMs` brak albo ≥ 3000 − `$CloseAnswerMs` | linia `cause render (...)` | jak wyżej |
| 9b, strona | `memberMs` < 3000 − `$CloseAnswerMs`, brak `closeReady` w 3000 ms | linia `cause page (...)` | gałąź produktu (Task 9) |
| 9b, bez dokumentu | żaden odczyt nowego dokumentu przed stopem | linia `cause unknown (no new document read before the stop)` | znany czerwony krok DW-230, `Update` |
| Powtórny seek, ta sama klatka | seek nr ≥ 2, czas stoi na lądowaniu poprzedniego seeka przez `$RestoreSameFrameMs` | `how = sameFrame`, czekanie kończy się po ~3 s | werdykt z `at` po pauzie |
| Pierwszy seek bez ruchu | seek nr 1, czas = czas sprzed seeka | `how = timeout` po 10 s, nigdy `sameFrame` | jak dziś |
| Inny odcinek, próbka poza odtwarzaczem | po pauzie `onWatch` false albo `view` false przez 3 s | `now = null`, `wayBack = unknown`, bez seeka, problem `after the pause not on the player` | problem w werdykcie |
| `video` późno | `Test-OkResumes`: brak `video` w 20 s, jest w kolejnych 20 s | problem jak dziś z `video after N s`, rekord `<step>-video` | czerwony jak dziś |
| `video` wcale | brak `video` w 40 s | problem z `none in 40 s` i stanem strony | czerwony jak dziś |

</intent-contract>

## Code Map

Maszyna planu: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

- `tools/check-netflix-pause.ps1` -- jedyny plik kodu (ASCII, CRLF). Stałe l. 115–141 (`$CloseDeadlineMs = 3000`). `Get-RestoreNext` l. 292, `Get-RestoreProblems` l. 303, `Restore-Position` l. 443 (pętla seeków l. 457–480, warunek czekania l. 468–474, `tries` l. 478, `Note` l. 489). `Test-PlayingProbe`/`Update-FirstPlaying` l. 377–390 (pierwsza połowa DW-214, zostaje). `Invoke-OtherTitleWayBack` l. 495 (próbka po pauzie l. 506–508). `Get-CloseProblems` l. 560 (`-Kind watch` l. 579–590). `Invoke-SelfTest` l. 673: `$restoreRun` l. 685 (stub `Get-Probe`, `Wait-For` 5 obrotów), `$otherRun` l. 722 (parametry pozycyjne: dodawaj nowe tylko na końcu), lista `$cases`, wypis `ok   <name>` l. 1122. `$ProbeExpression` l. 1478 (`onWatch`, `view`). `Test-OkResumes` l. 1593 (czekanie 20 s l. 1598, problem l. 1600). `Get-CloseMs` l. 1740, `Wait-BrowseDocument` l. 1749 (używa go też 9c2 l. 2426: bez zmiany zachowania). Krok 8e l. 2211–2233, krok 9 l. 2243, krok 9b l. 2252–2292 (`$closeStep` l. 2273). Nagłówek `.DESCRIPTION` l. 40–84 opisuje kroki.
- `tools/MediaStation.Checks.psm1` -- `Wait-For` (odpytywanie co 100 ms, l. 91). Tylko czytać.
- `web/page/runtime/runtime.ts` l. 204–232, `close.ts`, `bridge.ts`, `screen.ts` -- droga `prepareClose` → `markClose` → `location.assign('/browse')` → następny dokument: `takeClose` przed `hello`, `closeReady` przy pierwszym `screen`. Zmiana tylko w gałęzi produktu (Task 9).
- `web/page/drivers/netflix/driver.ts` -- `closePath` l. 767; ekran `browse` wymaga `a[data-uia="nav-home"]` (`MEMBER_PAGE` l. 51, `recognizeScreen` l. 510). Tylko czytać.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` l. 322–327 -- AD-7 „Ukryte okno”: pierwszy bajt serwera 1662–2315 ms z 3 s, timery ukrytej strony 1 Hz. Tylko czytać.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (UTF-8, CRLF) -- DW-165 l. 1696, DW-211 l. 2196, DW-214 l. 2234, DW-230 l. 2416, DW-255 l. 2715.
- Dowody: `%LOCALAPPDATA%\MediaStation\logs\netflix-pause-evidence-<ts>\measurements.jsonl` i `mediastation-<data>.jsonl`. Kontrola szuka `src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe` w repo, z którego biegnie.

## Tasks & Acceptance

**Execution:**
- [ ] `tools/check-netflix-pause.ps1` -- DW-230: `$MoveDocumentExpression` (strona liczy `browse` z `location.pathname` i zwraca JSON: `browse`, `origin = performance.timeOrigin`, z wpisu `navigation`: `unloadEventEnd`, `requestStart`, `responseStart`, `domInteractive`, oraz `member = !!document.querySelector('a[data-uia="nav-home"]')`, `visibility`); `Wait-BrowseDocument -Move` (tylko 9b): zapisuje czas UTC pierwszego nieudanego `evaluate`, pierwszego odczytu `/browse` z rekordem i pierwszego `member`, odpytuje dalej do `member`, nieudanego `evaluate` albo 5 s od OK na „Zamknij”; czysta `Get-CloseMove -Entries -Document` (ms od `pagePrepareCloseDelivered`: `navStartMs`, `firstByteMs`, `interactiveMs`, `memberMs`, `failedMs`, `seenMs`, `helloMs`, `readyMs`, `resolvedMs`; brak to `$null`); czysta `Get-CloseWatchCause -Move` z regułą Design Notes; `$closeStep.move` i `$closeStep.cause` w `Note` i rekordzie `close-watch`; `Get-CloseProblems -Kind watch` dodaje linię przyczyny, gdy nie ma `ready` -- przyczyna i fazy w każdym przebiegu.
- [ ] `tools/check-netflix-pause.ps1` -- DW-211: `$RestoreSameFrameMs = 3000`, skrypt `$restoreClock` (ms ze `Stopwatch`), czysta `Test-RestoreLanded -T -Before -Seen -Start -Repeat -StoodMs` (`moved`, `sameFrame` albo `''`), warunek czekania w `Restore-Position` z niej; każdy wpis `tries` dostaje `how` (`moved`, `sameFrame`, `timeout`) i `waitMs`; `Note` je wypisuje -- krótsze czekanie bez zmiany werdyktu.
- [ ] `tools/check-netflix-pause.ps1` -- DW-214: czysta `Get-PausedPosition -Probe` (`t` tylko przy `onWatch` i `view` true); `Invoke-OtherTitleWayBack` czeka do 3 s na próbkę na odtwarzaczu, bierze `now` z tej funkcji, rekord dostaje `onPlayer`, a problem `unknown` mówi `after the pause not on the player`, gdy próbka była poza nim -- druga połowa DW-214.
- [ ] `tools/check-netflix-pause.ps1` -- DW-255: `Test-OkResumes` mierzy `videoMs` (od startu czekania do pierwszej próbki z `video` i `readyState` ≥ 2); bez niej czeka do `$LateVideoSeconds = 20` s dłużej tylko dla rekordu; rekord `<step>-video` z `videoMs`, `lateVideoMs`, ostatnią próbką (`video`, `readyState`, `paused`, `onWatch`, `view`, `visibility`, `prompt`), liczbą `pageHello` i nazwą ostatniego `pageScreen` od startu funkcji; czysta `Get-ResumeVideoProblem` buduje tekst problemu (`video after N s` albo `none in 40 s` i stan strony) -- werdykt bez zmiany (problem po 20 s).
- [ ] `tools/check-netflix-pause.ps1` -- `Invoke-SelfTest`: przypadki z prefiksami nazw `close move (DW-230)`, `close cause (DW-230)` (każdy wiersz I/O 9b), `restore landing (DW-211)` (macierz `Test-RestoreLanded`), `restore run (DW-211)` (na `$restoreRun` z zegarem: każdy odczyt `Get-Probe` dodaje 1000 ms; ramki `@(0.0, 6.042, 19.0)`, start 12.459: `tries[0].how = moved`, `tries[1..2].how = sameFrame`, 3 seeki, ostatni na 12.459, jeden problem; pierwszy seek bez ruchu daje `timeout`; `tries.Count = attempts`), `paused position (DW-214)`, `other title run (DW-214)` (nowy parametr `$otherRun` na końcu: `on`, `offWatch`, `noView`; poza odtwarzaczem bez seeka, `unknown`, jeden problem), `resume video (DW-255)`; istniejące przypadki bez zmiany asercji -- dowód reguł bez aplikacji.
- [ ] `tools/check-netflix-pause.ps1` -- nagłówek `.DESCRIPTION`: kroki 9, 9b, 9c2 i `Test-OkResumes` z nowymi rekordami i regułą przyczyny 9b -- opis zgodny z kodem.
- [ ] `tools/run-all-check-selftests.ps1` -- self-testy i merge checks z `## Verification` (bez żywych), w 5.1 i pwsh 7 -- przed żywym przebiegiem.
- [ ] `tools/check-netflix-pause.ps1` (żywy przebieg) -- etap dev, raz (brief i lekcja epiki): `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, potem `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1`; w Implementation Notes: maszyna, kod wyjścia, katalog dowodów, `move` i `cause` 9b, `tries` z `how`/`waitMs` obu dróg powrotu, rekord `page-error-hidden-video`. Kod 2: jeden ponowny przebieg; drugi kod 2 idzie do `Open` handoffu. Czerwony krok spoza 9b i 8e: rekordy w Implementation Notes i porównanie z dowodami; Dev nie wyłącza go -- dane dla reguł.
- [ ] `web/page/runtime/*` -- tylko gdy przebieg da `cause page`: naprawa w granicach AD-7, tak by następny dokument z `nav-home` odpowiadał `closeReady` przed terminem, z testem Vitest o nazwie z `closeReady na /watch` (ukryty dokument ze znacznikiem `ms-close-ready`); `npm run contracts`, `npm run typecheck`, `npm test`; gdy naprawa wymaga zmiany reguły AD-7, HALT `blocked` z pytaniem dla Ticket Leada -- produkt tylko na dowód.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-211 i DW-214: `status: done 2026-11-28` z `resolution` (reguła, przypadki, rekord przebiegu); DW-165, DW-255, DW-230: `Update 2026-11-28 (auto), Dev 13.11, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)` (albo maszyna, którą Dev ustali poleceniem z AGENTS.md) z rekordami przebiegu dev (DW-230: `cause` i fazy) -- rejestr po dev; końcowe statusy DW-230, DW-165, DW-255 pisze etap weryfikacji (`## Verification`).

**Acceptance Criteria:**
- Given gałąź po zmianach, when `-SelfTest` biegnie w Windows PowerShell 5.1 i w pwsh 7, then każdy kończy się kodem 0 i `SELFTEST PASS`, wypis ma linie `ok   ` dla każdego prefiksu z Task 5, a nie ma linii `info: title id not applicable`.
- Given chwilowa sabotażowa zmiana (`Test-RestoreLanded` nigdy nie daje `sameFrame`; `Get-PausedPosition` zwraca `t` bez sprawdzenia; `Get-CloseWatchCause` zawsze `server`), when `-SelfTest` biegnie, then każda sabotażowa zmiana daje `FAIL` w przypadku swojego prefiksu, a po cofnięciu zmiany wraca `SELFTEST PASS`.
- Given żywy przebieg dev, when kontrola kończy krok 9b, then jej log ma linię `close from /watch:` z `move` (fazy w ms od dostarczenia albo `null`) i `cause`, a rekord `close-watch` w `measurements.jsonl` ma te same pola bez tytułu i ścieżki.
- Given żywy przebieg dev, when biegnie droga powrotna kroku 9 i 9c2, then każda linia `restore (...)` w logu i każdy rekord `restore` ma `tries` z `how` i `waitMs` dla każdego seeka.
- Given żywy przebieg dev, when biegnie `Test-OkResumes`, then `measurements.jsonl` ma rekord `<step>-video` z `videoMs` dla każdego kroku, który go woła, w tym `page-error-hidden-video`.
- Given wynik przebiegu dev, when Dev stosuje regułę DW-230 z Design Notes, then Implementation Notes mają jedną z trzech decyzji (zielony w werdykcie, znany czerwony krok z DW-230, gałąź produktu) z rekordem, a `deferred-work.md` ma wpisy z Task 10.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Dowody DW-230 przed przebiegiem (2026-11-28 (auto), Plan 13.11, ran on UM760).** Rekordy `close-watch` 19 przebiegów z 2026-11-09…11-15: 16 `ready` (`closeMs` 1805–2467), 3 `timeout` z 2026-11-13 (`-215535`, `-224243`, `-225317`), wszystkie na jednym tytule z konta i bez `pageHello` w 3 s. Ostatnie trzy przebiegi (2026-11-14 ×2, 2026-11-15) są zielone. W zielonych `pageHello`, `pageScreen {browse}` i `pageCloseReady` przychodzą w tej samej milisekundzie, 2,0–2,5 s po dostarczeniu: jedno opróżnienie kolejki przy pierwszym `screen` (AD-7 „Ukryte okno”). AD-7 mierzy sam pierwszy bajt serwera na 1662–2315 ms z 3 s. Wniosek: wady produktu nie udowodniono, margines jest wąski, a czerwień to wynik `timeout`. Fazy z rekordu `move` rozstrzygają, która część przejścia zjada termin.

**Reguła przyczyny 9b (`Get-CloseWatchCause`).** Czasy w ms od `pagePrepareCloseDelivered`, `D = $CloseDeadlineMs`, `$CloseAnswerMs = 500` (paczka mutacji 100 ms i dostarczenie przez binding):
1. `ready`: `readyMs` ≥ 0 i < `D`.
2. `unknown`: brak odczytu nowego dokumentu.
3. `server`: `firstByteMs` ≥ `D` albo `interactiveMs` ≥ `D` (dokument Netflixa przyszedł po terminie).
4. `render`: `memberMs` brak albo ≥ `D − $CloseAnswerMs` (Netflix nie narysował `/browse` z `nav-home` przed terminem).
5. `page`: w pozostałych przypadkach (PageRuntime mógł rozpoznać `browse`, a nie odpowiedział).

Linia problemu: `close, watch: cause <cause> (first byte <n> ms, interactive <n> ms, nav-home <n> ms, hello <n> ms after the delivery, deadline 3000 ms)`, z `none` dla braku.

**Decyzja DW-230 w tym wpisie (auto).** Każdy żywy przebieg liczy 9b w werdykcie. `page` w którymkolwiek przebiegu: gałąź produktu (Task 9), a weryfikacja dodaje `npm test` i `--smoke netflix`. `server`, `render` albo `unknown`: ten przebieg ma 9b jako znany czerwony krok z nazwą (krok 9b, DW-230), a DW-230 dostaje `Update` z rekordem i zostaje `open`. 9b zielony w przebiegu dev i w obu przebiegach weryfikacji: DW-230 `status: done` z `resolution` (krok w werdykcie, fazy i margines z rekordów, czerwień nazywa odtąd swoją przyczynę).

**DW-211 (`Test-RestoreLanded`).** `moved` jak dziś: czas ruszył od czasu sprzed seeka i trafił w tolerancję albo stanął. `sameFrame` tylko dla seeka nr ≥ 2 (`Repeat`), gdy czas stoi w 0,05 s od lądowania poprzedniego seeka przez `$RestoreSameFrameMs` od powrotu seeka. Pierwszy seek nigdy nie dostaje `sameFrame`, więc czas sprzed seeka nie jest jego lądowaniem (DW-165). Werdykt bierze `at` po pauzie i `$RestoreSettleMs`, więc wczesne `sameFrame` daje najwyżej jeszcze jeden seek albo problem, nigdy fałszywe trafienie. 3000 ms zamiast 10 s: krótsze czekanie z zapasem na opóźniony odczyt z przypadku 12.2; `waitMs` kalibruje to w kolejnych przebiegach.

**DW-255.** Decyzja z przebiegów tego wpisu: 8e zielony we wszystkich → DW-255 `Update` z `videoMs` każdego przebiegu, `open`. 8e czerwony z `video after N s` → tempo kroku: Dev albo weryfikacja zapisuje to w `Update`. 8e czerwony z `none in 40 s` i stanem strony → Netflix: 8e jako znany czerwony krok z DW-255 w tym przebiegu, `Update`.

**Decyzje (2026-11-28 (auto), Plan 13.11).** (1) Żywy przebieg w etapie dev to Task planu, a nie pozycja E2E: brief i lekcja epiki go wymagają, a reguła DW-230 potrzebuje jego rekordów. (2) Brief i `verify` dają 3 żywe przebiegi (dev 1, weryfikacja 2) zamiast reguły „najwyżej raz” z DW-166; dryf pozycji o kilka sekund przyjął użytkownik (D1 odbioru epiki 12). (3) Brak zmiany terminu 3 s i reguły AD-7: to decyzje architektury.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: kod 0, `SELFTEST PASS`, bez `info: title id not applicable`.
- `pwsh -NoProfile -File tools/check-netflix-pause.ps1 -SelfTest` -- expected: jak wyżej.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1` i `pwsh -NoProfile -File tools/check-checks-module.ps1` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1` i `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-all-check-selftests.ps1` i `pwsh -NoProfile -File tools/run-all-check-selftests.ps1` -- expected: kod 0, `SELFTESTS PASS` (ok. 7 min każdy).
- `dotnet test` -- expected: kod 0 (merge check; znany flake DW-348 porównaj z `master`).
- Tylko w gałęzi produktu, w `web/`: `npm run contracts`, `npm run typecheck`, `npm test` -- expected: kod 0, test `closeReady na /watch` zielony.
- `git diff --stat` -- expected: tylko zmienione linie (CRLF zachowany).

**E2E (fp-e2e stage):**
- Dwa przebiegi `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-pause.ps1` na bieżącej maszynie, po kolei, po `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi. Oczekiwane: kod 0 z krokiem 9b w werdykcie. Czerwony 9b z `cause server`, `render` albo `unknown` to znany czerwony krok (krok 9b, DW-230) według Design Notes; `cause page` to wynik `fail`. Ekran `limit` daje nie dotyczy z powodem.
- Po każdym przebiegu: linia `close from /watch:` z `move` i `cause`, `tries` z `how` i `waitMs` w rekordach `restore`, rekord `page-error-hidden-video` z `videoMs`.
- Po obu przebiegach etap pisze w `deferred-work.md`: DW-230 `status: done` albo `Update` według Design Notes; DW-165 i DW-255 `Update` z rekordami obu przebiegów (DW-255 według reguły z Design Notes).
- Tylko gdy gałąź produktu biegła: `--smoke netflix` z publikacji gałęzi kończy się kodem 0.

## Auto Run Result

Status: ready-for-dev
Etap: plan (Plan 13.11), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` z `risk: medium` (bez podniesienia: kod produktu zmienia się tylko w gałęzi `page`). Dowody DW-230 z 19 rekordów `close-watch` (2026-11-09…11-15) i AD-7 „Ukryte okno” w Design Notes; reguła przyczyny 9b, reguła DW-211 i decyzje DW-230/DW-255 zapisane jako (auto). Brak blokady.
