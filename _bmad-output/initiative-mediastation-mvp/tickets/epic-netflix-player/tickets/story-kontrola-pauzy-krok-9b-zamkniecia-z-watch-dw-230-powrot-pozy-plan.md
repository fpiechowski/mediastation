---
title: 'Kontrola pauzy: krok 9b zamknięcia z watch (DW-230), powrót pozycji (DW-165, DW-211, DW-214) i krok 8e (DW-255)'
type: 'bugfix'
ticket: '11'
created: '2026-11-28'
status: 'built'
baseline_revision: 'aefd181f46827e3a6349ef0af96d711406f0f637'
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

Dev 13.11, 2026-11-28 (auto), maszyna UM760 (MEDIASTATION, F7BSI, EliteMini Series; sprawdzone poleceniem z AGENTS.md).

**Zmiany (jeden plik kodu: `tools/check-netflix-pause.ps1`, CRLF zachowany, diff 296+/26-; poza nim `deferred-work.md`):**
- DW-211: stała `$RestoreSameFrameMs = 3000`, zegary `$restoreClock` i `$resumeClock` (ze `Stopwatch`), czysta `Test-RestoreLanded -T -Before -Seen -Start -Repeat -StoodMs` (`moved`, `sameFrame` albo pusty ciąg; `-Repeat` to lądowanie poprzedniego seeka, `$null` dla pierwszego), warunek czekania w `Restore-Position` z niej; `tries` ma `how` i `waitMs`, a linia `restore (...)` je wypisuje.
- DW-214 (druga połowa): czysta `Get-PausedPosition`; `Invoke-OtherTitleWayBack` czeka do 3 s na próbkę na odtwarzaczu, rekord ma `onPlayer`, a problem `unknown` mówi `after the pause not on the player`.
- DW-230: `$MoveDocumentExpression`, `Wait-BrowseDocument -Move` (zwraca `onBrowse` i czasy UTC: pierwszy nieudany `evaluate`, pierwszy odczyt `/browse`, pierwszy `nav-home`, plus liczby z wpisu `navigation`), czyste `Get-CloseMove` i `Get-CloseWatchCause`, `$CloseAnswerMs = 500`, `move` i `cause` w `$closeStep`; `Get-CloseProblems -Kind watch` dodaje linię przyczyny, gdy przyczyna to nie `ready`. Krok 9b zostaje w werdykcie, nic go nie wyłącza w kodzie.
- DW-255: `Wait-ResumeVideo` (rekord `<step>-video`: `videoMs`, `lateVideoMs`, ostatnia próbka, `hellos`, `screen`), czysta `Get-ResumeVideoProblem` (`video after N s` albo `none in 40 s` ze stanem strony); `Test-OkResumes` używa ich, werdykt zostaje na 20 s. `Wait-ResumeVideo` ma parametr `-Read` (odczyt wpisów logu), bo `check-run-entries.ps1` (reguła single-source) nie pozwala definiować `Get-RunEntries` poza modułem, także jako atrapa w `-SelfTest`.
- Nagłówek `.DESCRIPTION`: kroki 8e, 9, 9b, 9c2 opisane zgodnie z kodem.
- Wszystkie funkcje czyste i `Wait-ResumeVideo` leżą nad `Invoke-SelfTest`, bo `-SelfTest` kończy skrypt przed definicjami niżej.

**Odstępstwa od planu:** (1) `Get-CloseMove` liczy czas wpisów własnym `DateTimeOffset::Parse`, bo `Get-Timestamp` leży pod `exit` samotestu. (2) `Wait-BrowseDocument -Move` czeka 5 s od wywołania (plan: 5 s od OK na „Zamknij"). (3) `-Repeat` w `Test-RestoreLanded` to poprzednie lądowanie (nie przełącznik), bo reguła `sameFrame` potrzebuje tej wartości. (4) Rekord `<step>-video` biegnie przez `Add-Jsonl` w `Test-OkResumes`, nie w `Wait-ResumeVideo`.

**`-SelfTest` (5.1 i pwsh 7):** 260 przypadków, `SELFTEST PASS`, kod 0, bez linii `info: title id not applicable`. Nowe prefiksy z `ok   `: `close move (DW-230)` (5), `close cause (DW-230)` (12), `restore landing (DW-211)` (9), `restore run (DW-211)` (3), `paused position (DW-214)` (5), `other title run (DW-214)` (3), `resume video (DW-255)` (4). Sabotaż po kolei, każdy tylko w swoim prefiksie, potem cofnięty (`cmp` z kopią, `SELFTEST PASS`): `Test-RestoreLanded` bez `sameFrame` -> 2 FAIL (`restore landing`, `restore run`); `Get-PausedPosition` bez sprawdzenia `onWatch` i `view` -> 4 FAIL (`paused position` x2, `other title run` x2); `Get-CloseWatchCause` zawsze `server` -> 7 FAIL (`close cause`).

**Inne polecenia:** `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i pwsh 7: kod 0. `tools/run-all-check-selftests.ps1` (dwa równoległe przebiegi, każdy robi oba silniki): wszystkie PASS poza `check-netflix-dpad`, który padł na `check-run-entries.ps1` (single-source: moja atrapa `Get-RunEntries`); po naprawie (`-Read`) `check-netflix-dpad.ps1 -SelfTest` w 5.1 i pwsh 7: `SELFTEST PASS`, 355 przypadków. `dotnet test`: kod 0, 5425 testów zaliczonych, 0 niezaliczonych. `dotnet restore` w worktree było potrzebne przed `dotnet publish` (świeży worktree).

**Przebiegi na żywo (UM760, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` z gałęzi, potem `tools/check-netflix-pause.ps1`):**
- Przebieg 1, dowody `netflix-pause-evidence-20261128-021844`, kod 1: `VERDICT FAIL (3 problems)`. Krok 8e: `page-error-hidden: no video to resume 20 s after the return, none in 40 s (video False, readyState none, paused none, onWatch True, view True, visibility visible, prompt False, hellos +0, last screen none)`; `videoMs` kroków `reload`, `loading`, `return-in-wait`, `page-error` to 3-6 ms. Skutek: krok 9 bez odtwarzacza (`the seek failed with no position read`, 1 seek, pozycja sprzed przebiegu 249,17 s) i przerwanie `the position is not back`, więc 9b nie biegł. Decyzja według Design Notes DW-255: `none in 40 s` ze stanem strony = Netflix, 8e to w tym przebiegu znany czerwony krok (DW-255). Dev go nie wyłączył; to dane dla reguły. Przebieg nie zmienił konta poza pozycją (dryf przyjęty, D1 odbioru epiki 12).
- Przebieg 2 (jedyny ponowny przebieg: kod 1 nie był kodem 2, ale 9b bez danych nie dałby decyzji DW-230), dowody `netflix-pause-evidence-20261128-022416`, kod 0, `VERDICT PASS`. Krok 9b w werdykcie. Linia `close from /watch`: `cause = ready`, `closeMs` 2141, `move` = `navStartMs` 0, `firstByteMs` 2086, `interactiveMs` null, `memberMs` null, `failedMs` 6292, `seenMs` 2106, `helloMs` 2115, `readyMs` 2116, `resolvedMs` 2117. Rekord `close-watch` ma te same pola, bez tytułu i ścieżki. `interactiveMs` i `memberMs` puste: jeden odczyt dokumentu przy 2106 ms, a następny `evaluate` wrócił dopiero z błędem przy 6292 ms (wątek strony zajęty, potem zakończony proces).
- `restore` (way back): 1 seek, `{target 252.17, before 254.21, at 252.17, how moved, waitMs 17}`; `restore (browse title)`: 1 seek, 252,17 s do 252,17 s, `moved`, 9 ms. `sameFrame` nie wystąpiło na żywo (brak powtórnego seeka), dowód tylko w `-SelfTest`.
- Rekordy `<step>-video` przebiegu 2: `reload` 6 ms, `loading` 4, `return-in-wait` 4, `page-error` 3, `page-error-hidden` 4 (`lateVideoMs` null, `hellos` 0, `screen` null).

**Decyzja DW-230 (auto, 2026-11-28):** zielony krok w werdykcie. W przebiegu 2 `cause = ready` (884 ms marginesu z 3000 ms, pierwszy bajt 2086 ms: wąski margines tworzy serwer Netflixa, zgodnie z AD-7 1662-2315 ms). `cause page` nie wystąpiło, więc brak gałęzi produktu (Task 9 pominięty, `web/page` bez zmian). DW-230 zostaje `open` z `Update`; końcowy status pisze weryfikacja po dwóch przebiegach.

**Decyzja DW-255 (auto, 2026-11-28):** przebieg 1 to `none in 40 s` ze stanem strony: Netflix, znany czerwony krok 8e z DW-255; przebieg 2 zielony. `Update` w DW-255, zostaje `open`.

**Wpisy rejestru (`deferred-work.md`):** DW-211 i DW-214 `status: done 2026-11-28` z `resolution`; DW-165, DW-230, DW-255 dostały `Update 2026-11-28 (auto), Dev 13.11`.

## Plan Change Log

## Review Triage Log

### 2026-11-28 — Review pass
- verdicts: 30 findings — high 0, medium 1, low 15, false 14, maybe-false 0
- findings:
  - `[low]` `[reject]` Blind hunter 1: `sameFrame` zaczyna odliczanie od odczytu sprzed seeka, wolny seek może dać fałszywe `sameFrame` — to jest świadoma reguła Design Notes (3 s z zapasem, wczesne `sameFrame` daje najwyżej jeszcze jeden seek albo problem, nigdy fałszywe trafienie); na żywo seeki lądują po 9-17 ms; naprawa zmienia regułę planu i dodaje gałęzie.
  - `[low]` `[reject]` Blind hunter 2: brak przypadku `-SelfTest` dla lądowania dłuższego niż 3 s — to ta sama zaakceptowana granica reguły co wyżej; przypadek pokazałby tylko, że granica istnieje.
  - `[false]` `[reject]` Blind hunter 3: DW-211 i DW-214 `done` na samym `-SelfTest` — `verify` biletu wprost każe: „Wpisy DW-211 i DW-214 dostają `status: done`”; resolution nazywa, czego na żywo nie widziano.
  - `[low]` `[patch]` Blind hunter 4: przerwanie odczytu po jednym nieudanym `evaluate` po `/browse` daje `memberMs` null i etykietę `render` — poprawione: odczyt kończy się dopiero po 3 nieudanych `evaluate` z rzędu (`Wait-BrowseDocument -Move`), z przypadkami `close read (DW-230)`.
  - `[false]` `[reject]` Blind hunter 5: `$CloseAnswerMs = 500` bez pomiaru — to wartość Design Notes planu (paczka mutacji 100 ms i dostarczenie), a granicę `render`/`page` kalibrują kolejne rekordy `move`; zły skutek nie został pokazany.
  - `[false]` `[reject]` Blind hunter 6: zegar od dostarczenia a `closeMs` od decyzji — czerwony krok ma i tak linię `closeResolved N ms after the decision, expected under 3000` z `Get-CloseProblems`, więc nie jest cichy; reguła `ready` od dostarczenia jest z Design Notes i macierzy.
  - `[false]` `[reject]` Blind hunter 7: czekanie 8 s → 5 s i pętla bez powrotu na `/browse` w `-Move` — 5 s jest w planie (Task 1), a pętlę `-Move` pokrywa teraz sześć przypadków `close read (DW-230)` (patrz wiersz weryfikacji).
  - `[false]` `[reject]` Blind hunter 8: dodatkowe 20 s czekania może zmienić stan konta — strona trzyma pauzę do OK (nagłówek kontroli), więc spóźnione `video` jest wstrzymane; dłuższy zajęty ekran tylko w kroku, który i tak jest czerwony.
  - `[low]` `[patch]` Blind hunter 9: dwa źródła limitu 20 s — poprawione: stała `$ResumeVideoSeconds`, użyta w `Wait-ResumeVideo` i w tekście problemu.
  - `[low]` `[patch]` Blind hunter 10: stary komunikat w `Test-OkResumes` po `Get-ResumeVideoProblem` dubluje nowy — poprawione: tekst mówi, że `video` zniknęło przed OK.
  - `[false]` `[reject]` Blind hunter 11: nowe 3 s czekanie może dać nowy czerwony dla próbki spoza odtwarzacza — to zamierzony skutek biletu (DW-214 druga połowa: „sprawdzana pod `onWatch` i `view`”); ścieżkę `onPlayer` prawda, `t` null pokrywa istniejący przypadek `no position after the pause`.
  - `[false]` `[reject]` Edge case 1: `ready` od dostarczenia, a czerwony `closeMs` od decyzji — jak Blind hunter 6: czerwony krok ma linię `closeMs`.
  - `[low]` `[patch]` Edge case 2: odczyty fazowe to czasy próbkowania, wolny `evaluate` gubi `nav-home`, etykieta `render` — ta sama przyczyna co Blind hunter 4; naprawa jak tam (tolerancja błędów); opóźnienie próbkowania zostaje opisane w `Update` DW-230.
  - `[low]` `[reject]` Edge case 3: wczesne `sameFrame` na ostatnim seeku daje fałszywy problem pozycji — jak Blind hunter 1: zaakceptowana granica reguły, nie fałszywe trafienie.
  - `[low]` `[reject]` Edge case 4: odliczanie `sinceMs` zaczyna się przed skutkiem seeka — jak Blind hunter 1.
  - `[low]` `[patch]` Edge case 5: jeden przejściowy błąd `evaluate` kończy odczyt — jak Blind hunter 4 (3 błędy z rzędu).
  - `[low]` `[reject]` Edge case 6: ujemne fazy z dokumentu sprzed przesunięcia — odczyt `browse` jest tylko z dokumentu `/browse`, a `/watch` go nie daje, więc ścieżka nie jest osiągalna; zły skutek nie został pokazany.
  - `[low]` `[reject]` Edge case 7: `video` pojawia się między ostatnią próbką a rekordem — rekord i tekst problemu pokazują `video True, readyState 4`, więc przypadek jest widoczny, a okno to milisekundy.
  - `[low]` `[reject]` Edge case 8: pauza mogła zawieść, a czas się rusza — stara droga też brała `t` z próbki bez sprawdzenia `paused`; to nie jest skutek tej zmiany, a bilet każe sprawdzać `onWatch` i `view`.
  - `[false]` `[reject]` Edge case 9: plan wymienia `unloadEventEnd` i `requestStart`, a wyrażenie ich nie czyta — rozbieżność z planem bez skutku w kodzie; naprawa to edycja planu, więc odrzucona; odstępstwo zapisane w Implementation Notes.
  - `[false]` `[reject]` Edge case 10: awaria po `/browse` kończy odczyt, przed `/browse` nie — tak jest zaprojektowane i opisane w komentarzu funkcji; po poprawce z 3 błędami z rzędu zapis w komentarzu jest zgodny.
  - `[false]` `[reject]` Edge case 11: jak Blind hunter 6 i Edge case 1.
  - `[low]` `[patch]` Verification gap 1: brak przypadku, w którym strona wraca na odtwarzacz w trakcie 3 s prób — poprawione: tryb `offThenOn` w `$otherRun` i przypadek `other title run (DW-214): a page that comes back to the player within the tries is read there`; sabotaż (jedna próbka zamiast `Wait-For`) daje FAIL.
  - `[medium]` `[patch]` Verification gap 2: `Wait-BrowseDocument -Move` i jego wpięcie w krok 9b bez żadnego testu — poprawione: funkcja leży nad `Invoke-SelfTest`, a sześć przypadków `close read (DW-230)` biegnie na atrapie `Invoke-PageEvaluate` (pierwszy odczyt `/browse`, `nav-home`, błędy przed i po `/browse`, bez `-Move`); sabotaż progu błędów daje 2 FAIL.
  - `[low]` `[patch]` Verification gap, inne 1: stary komunikat w `Test-OkResumes` powtarza treść nowego — jak Blind hunter 10.
  - `[low]` `[patch]` Verification gap, inne 2: asercja `waitMs -lt 10000` w przypadku `restore run` jest zawsze prawdziwa przy 5 odczytach atrapy — poprawione na `-ge 5000` dla obu prób `sameFrame`.
  - `[false]` `[reject]` Intent alignment 1: krok 9b zielony raz, bez odtworzenia wcześniejszej czerwieni — opis, nie wada; plan i `verify` przewidują ten wynik (zielony krok w werdykcie, `Update`, `done` po dwóch przebiegach weryfikacji).
  - `[false]` `[reject]` Intent alignment 2: `sameFrame` i droga innego odcinka tylko w `-SelfTest` — opis; na żywo nie było powtórnego seeka ani innego odcinka, bilet żąda przypadków `-SelfTest`, a resolution wpisów nazywa tę granicę.
  - `[false]` `[reject]` Intent alignment 3: DW-255 rozstrzygnięty z jednego czerwonego i jednego zielonego przebiegu — opis; reguła z Design Notes (`none in 40 s` ze stanem strony = Netflix, wpis zostaje `open`), a weryfikacja dodaje dwa przebiegi.
  - `[false]` `[reject]` Intent alignment 4: instrumentacja (odpytywanie `evaluate`, 5 s) różni się od kontroli, która była czerwona — opis; wynika z planu, a rekordy `failedMs` i `seenMs` pokazują koszt odczytów.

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

Status: built
Etap: plan (Plan 13.11), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).
Wynik: plan na trasie `full` z `risk: medium` (bez podniesienia: kod produktu zmienia się tylko w gałęzi `page`). Dowody DW-230 z 19 rekordów `close-watch` (2026-11-09…11-15) i AD-7 „Ukryte okno” w Design Notes; reguła przyczyny 9b, reguła DW-211 i decyzje DW-230/DW-255 zapisane jako (auto). Brak blokady.

Etap: dev (Dev 13.11), 2026-11-28, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Zmiana:** `tools/check-netflix-pause.ps1` (jedyny plik kodu, CRLF) i `deferred-work.md`. Krok 9b zapisuje `move` (fazy w ms od dostarczenia) i `cause` (`ready`, `unknown`, `server`, `render`, `page`) i nazywa czerwień linią problemu; droga powrotna ma `Test-RestoreLanded` (`sameFrame` po 3 s dla seeka nr 2 i dalszych) i `how`/`waitMs` w `tries`; próbka innego odcinka po pauzie liczy się tylko na odtwarzaczu (`Get-PausedPosition`, `onPlayer`); `Test-OkResumes` zapisuje rekord `<step>-video` (`Wait-ResumeVideo`, `Get-ResumeVideoProblem`). `web/page` bez zmian.

**Pliki:** `tools/check-netflix-pause.ps1` (reguły, rekordy, 49 nowych przypadków `-SelfTest` (z 218 do 267), nagłówek `.DESCRIPTION`); `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (DW-211 i DW-214 `done`; `Update` w DW-165, DW-230, DW-255); ten plan.

**Przegląd (thorough, 4 soczewki):** 30 ustaleń: high 0, medium 1, low 15, false 14. Poprawione (patch, 6 wpisów, 1 medium): odczyt `Wait-BrowseDocument -Move` kończy się po 3 błędach z rzędu (z 6 przypadkami `close read (DW-230)`, funkcja nad `Invoke-SelfTest`); stała `$ResumeVideoSeconds`; komunikat `the video was gone when OK was about to resume it`; przypadek `offThenOn` dla drogi innego odcinka; asercja `waitMs` w `restore run`. Odroczone: 0. Odrzucone: wszystkie pozostałe z powodem w `## Review Triage Log` (m.in. granica 3 s reguły `sameFrame`, `$CloseAnswerMs` z Design Notes, `verify` biletu każący zamknąć DW-211 i DW-214).

**`followup_review_recommended`:** `false` (jeden wpis medium poprawiony, zero high). Nieudowodnione ryzyko poza tym: kod `Wait-BrowseDocument -Move` i `Wait-ResumeVideo` zmienił się po obu przebiegach na żywo (tolerancja 3 błędów, stała 20 s, przeniesienie funkcji); obie zmiany pokrywa `-SelfTest`, a dwa przebiegi weryfikacji biegną już na końcowym kodzie.

**Weryfikacja (UM760):** `check-netflix-pause.ps1 -SelfTest` w 5.1 i pwsh 7: kod 0, `SELFTEST PASS: 267 cases`, bez `info: title id not applicable` (po poprawkach przeglądu; przed nimi 260). Sabotaż trzech reguł (`Test-RestoreLanded` bez `sameFrame`, `Get-PausedPosition` bez sprawdzenia, `Get-CloseWatchCause` zawsze `server`) daje FAIL tylko w przypadkach swojego prefiksu, a cofnięcie przywraca PASS; po przeglądzie sabotaż progu błędów i drogi `offThenOn` też daje FAIL. `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i 7: kod 0. `check-netflix-dpad.ps1 -SelfTest` (kontrola, która uruchamia `check-run-entries.ps1`) w 5.1 i 7: PASS. `run-all-check-selftests.ps1`: przed poprawką atrapy `Get-RunEntries` jedyny czerwony był `check-netflix-dpad` (reguła single-source), po niej ten przypadek zielony. `dotnet test`: kod 0, 5425 zaliczonych, 0 niezaliczonych. Na żywo dwa przebiegi dev: kod 1 (8e `none in 40 s`, DW-255, przerwane w kroku 9) i kod 0 z 9b w werdykcie (`cause ready`, `closeMs` 2141).

**Decyzje (auto):** DW-230: zielony krok w werdykcie, bez gałęzi produktu; DW-255: Netflix (znany czerwony krok 8e w przebiegu 1); DW-230, DW-165, DW-255 zostają `open` z `Update`, DW-211 i DW-214 `done`. Dla etapu weryfikacji: dwa przebiegi na żywo z 9b w werdykcie; końcowe statusy DW-230, DW-165 i DW-255 pisze weryfikacja.

**Ryzyka:** `sameFrame` i droga innego odcinka nie biegły na żywo (dowód w `-SelfTest`); `interactiveMs` i `memberMs` bywają puste, gdy wątek strony jest zajęty (odczyt `evaluate` czeka); koszt 40 s zamiast 20 s tylko w czerwonym kroku 8e.


## Verification checks

Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`; sprawdzone poleceniem z AGENTS.md). HEAD: `1d5417fbfc9fde7f1770819914037c811a3b59d1`. Czas: 2026-11-28, 02:3x-03:10 UTC. Etap Verification 13.11 (sesja bez udziału w kodzie).

| # | Scenariusz (`verify` / kryterium) | Polecenie lub czynność | Wynik | Dowód |
|---|---|---|---|---|
| 1 | `-SelfTest` w 5.1 i pwsh 7, bez `info: title id not applicable` (AC1) | `tools/check-netflix-pause.ps1 -SelfTest` w obu silnikach | pass | oba kod 0, `SELFTEST PASS: 267 cases`, brak linii `title id not applicable`; linie `ok   ` dla każdego prefiksu: close move 5, close cause 13, restore landing 9, restore run 3, paused position 5, other title run 4, resume video 4 |
| 2 | `check-checks-module.ps1` i `check-run-entries.ps1` w 5.1 i 7 | cztery uruchomienia | pass | wszystkie kod 0 |
| 3 | `tools/run-all-check-selftests.ps1` w 5.1 i 7 | dwa uruchomienia | pass | oba kod 0, `SELFTESTS PASS: 24 checks x 2 editions` (422 s, 0 failed runs) |
| 4 | `dotnet test` (merge check) | `dotnet test` | pass | kod 0, 5426 testów: 5425 zaliczonych, 0 niezaliczonych, 1 pominięty |
| 5 | CRLF zachowany | `git diff aefd181 --stat` | pass | `tools/check-netflix-pause.ps1`: 349 dodanych, 39 usuniętych linii (nie cały plik); `deferred-work.md`: kilka linii |
| 6 | Sabotaże reguł (AC2) | nie powtarzane; czytane tylko przypadki | pass (czytanie) | dev zapisał sabotaż trzech reguł z FAIL w swoich prefiksach; przypadki `restore landing`, `paused position`, `close cause` asercją sprawdzają wynik reguły (`sameFrame`, `t` null poza odtwarzaczem, przyczyna z fazami), więc sabotaż by je zaczerwienił. Kodu skryptu nie zmieniałem (zakaz etapu) |
| 7 | Żywy przebieg 1, kod 0 z 9b w werdykcie (`verify`, AC3-AC5) | `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true` (kod 0), `tools/check-netflix-pause.ps1` | pass | kod 0, `VERDICT PASS`, dowody `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-pause-evidence-20261128-025238`. 9b: `cause = ready`, `closeMs` 2055, `move` = navStartMs -1, firstByteMs 1987, interactiveMs null, memberMs null, failedMs 6193, seenMs 2006, helloMs 2022, readyMs 2023, resolvedMs 2024; rekord `close-watch` ma te same pola, bez tytułu i ścieżki. `restore (way back)`: `tries` `[{target 249.17, before 254.16, at 249.17, how moved, waitMs 251}]`; `restore (browse title)`: `how moved`, `waitMs` 20. Krok 8e zielony: `page-error-hidden-video` `videoMs` 3 (`reload` 5, `loading` 3, `return-in-wait` 5, `page-error` 4) |
| 8 | Żywy przebieg 2, kod 0 z 9b w werdykcie | to samo polecenie | pass | kod 0, `VERDICT PASS`, dowody `C:\Users\Użytkownik\AppData\Local\MediaStation\logs\netflix-pause-evidence-20261128-025818`. 9b: `cause = ready`, `closeMs` 1979, `move` = navStartMs 0, firstByteMs 1928, interactiveMs null, memberMs null, failedMs 6103, seenMs 1947, helloMs 1954, readyMs 1955, resolvedMs 1957. `restore (way back)` 245.2 s do 245.2 s, `moved` po 16 ms; `restore (browse title)` `moved` po 18 ms. `page-error-hidden-video` `videoMs` 4 |
| 9 | Przyczyna DW-230 (`verify`: produkt albo Netflix, z dowodem) | czytanie rekordów `move` trzech zielonych przebiegów (dev 2, weryfikacja 1 i 2) | pass | `cause page` nie wystąpiło; `web/page` bez zmian (`git diff` nie dotyka `web/`), więc `npm test` i `--smoke netflix` nie dotyczą (gałąź produktu nie biegła). Pierwszy bajt 1928-2086 ms zjada margines z 3000 ms (AD-7: 1662-2315 ms) |
| 10 | Wpisy rejestru (`verify`): DW-211 i DW-214 `done`; DW-230 `done` albo `Update`; DW-165 i DW-255 `Update` | czytanie `deferred-work.md` i zapis końcowych statusów | pass | DW-211, DW-214 `status: done 2026-11-28` z dev; DW-230 ustawiony na `done 2026-11-28` z `resolution` (9b zielony w dev i w obu przebiegach weryfikacji, reguła z Design Notes); DW-165 i DW-255 dostały `Update` z rekordami obu przebiegów, zostają `open` |
| 11 | `sameFrame` i droga innego odcinka na żywo | żaden przebieg nie miał powtórnego seeka ani innego odcinka | not-applicable | brak powtórnego seeka (jeden seek w każdym powrocie) i ten sam tytuł w 9c2; dowód tych dróg to `-SelfTest` (wiersz 1), jak zapisał Dev. To nie zmienia werdyktu |

Uwagi (nie zmieniają werdyktu):
- `interactiveMs` i `memberMs` są `null` w obu przebiegach weryfikacji i w przebiegu dev 2, a linia `path: an evaluate failed during the move` pojawia się w każdym: odczyt fazowy `/browse` kończy się po pierwszym odczycie dokumentu, zanim `nav-home` jest widoczny. Rozróżnienie `render`/`page` nie ma jeszcze danych z żywego przebiegu; reguła ma je w `-SelfTest`. Przy czerwonym 9b linia przyczyny dałaby `unknown` albo `render` z niepełnymi fazami (domysł: odczyt wątku strony jest zajęty do zakończenia nawigacji).
- `navStartMs` = -1 w przebiegu 1: ujemna faza (plan zakładał, że ścieżka jest nieosiągalna); nie wpływa na `cause`, `ready` bierze `readyMs`.
- Plik `.gitattributes`/CRLF nie wymagał poprawki.

Verification verdict: pass