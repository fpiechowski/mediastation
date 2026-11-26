---
title: 'Przegląd kontroli check-osk-netflix i check-netflix-dpad: asercje kursora i zamknięcia, okna oczekiwania, niestały keydown i nowe pola z 8.19'
type: 'chore'
ticket: 17
created: '2026-11-26'
status: 'ready-for-dev'
baseline_revision: '8af0c8ddc5124a47f4233cd7f8d24ae67345168f'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-26. Ticket z drzewa: `tickets.py find _bmad-output/initiative-mediastation-mvp 11.17` (worktree nie ma `core.active_initiative`, więc folder jest podany jawnie).

Ryzyko `medium` (wpis: `low`): zmiana dotyka dwóch bramek regresji OSK i Netflixa oraz modułu `tools/MediaStation.Checks.psm1`, który importują wszystkie kontrole. Zła asercja daje fałszywą zieleń bramki. Produkt się nie zmienia.

<intent-contract>

## Intent

**Problem:** Kontrole `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1` mają 11 znanych luk z rejestru (DW-225, DW-238, DW-271, DW-272, DW-275, DW-276, DW-280, DW-291, DW-293, DW-298, DW-302): fałszywą czerwień (krok 7 `preview-control` od 11.16, późny autofokus, zła klasyfikacja lądowania), fałszywą zieleń (próbka po zamknięciu, pas wcięcia, shell bez `ShowShell`) i problemy bez diagnozy. Żadna z nich nie ma `-SelfTest`.

**Approach:** Każda nowa albo zmieniona decyzja kontroli to czysta funkcja (wejście: zmierzone wartości albo wpisy logu, wyjście: lista problemów lub werdykt), wołana przez krok na żywo. Obie kontrole dostają przełącznik `-SelfTest`, który uruchamia istniejące skrypty samotestu z przypadkami zielonym i czerwonym dla każdej poprawionej asercji. Każdy wpis rejestru dostaje jedno zdanie: poprawiony z przypadkiem `-SelfTest` albo odrzucony z powodem (rozstrzygnięcia niżej, w Design Notes).

## Boundaries & Constraints

**Always:**
- `-SelfTest` nie uruchamia aplikacji, Edge ani Netflixa, nie pisze `config\` i nie bierze blokady pierwszego planu. Gałąź stoi zaraz po bloku `param`, przed `Import-Module`, `Add-Type` i `SetProcessDPIAware`. Uruchamia skrypty samotestu jako procesy potomne tym samym hostem (`(Get-Process -Id $PID).Path`, więc 5.1 pod 5.1, pwsh pod pwsh), wypisuje wynik każdego i kończy się kodem 0 tylko wtedy, gdy wszystkie dały 0. Lista dla `check-osk-netflix.ps1`: `check-run-entries.ps1`, `check-dpad-title-steps.ps1`. Lista dla `check-netflix-dpad.ps1`: `check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1`, `check-run-entries.ps1`.
- Każda poprawiona asercja ma w tych skryptach przypadek zielony i czerwony; nazwa przypadku zaczyna się od numeru wpisu rejestru (np. `dw271-...`).
- Żaden krok, podkrok ani przypadek N/A nie znika. Nowy pomiar, który nie może się odbyć, jest jawnym problemem albo jawnym N/A z powodem, nigdy cichym przejściem.
- Problemy klawiszy strony mają ten sam format w obu kontrolach: `<krok>: the page saw keydown x<n> <rozbicie> <pochodzenie>`, jak dziś w `Assert-PageSilent`, i rekord `page-keys` w dowodach.
- Kod i komentarze po angielsku; rejestr i plan po polsku (`_bmad/custom/languages.toml`).
- Pliki `tools/*.ps1` zostają w kodowaniu i końcach linii, jakie mają (parser 5.1 musi je czytać).

**Never:**
- Zmiany w `src/`, `web/` (poza tym, że testy `web/` czytają `helpers.ps1` i `page-expressions.ps1`), `_bmad/custom/`, `AGENTS.md`, `tools/osk-overlay-probe/`.
- Złagodzenie asercji, żeby przeszła (np. usunięcie `cardHovered` z kontroli pozytywnej zamiast zatrzasku), ani wpis w `$ExcludedSteps`.
- Uruchamianie kontroli na żywo w etapie dev (należą do etapu E2E), uruchamianie innych `check-browserhost-*` (DW-322).
- Logowanie treści pola albo klawiszy z tekstem użytkownika (tylko nazwy klawiszy i liczby, jak dziś).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| DW-271 stały rozjazd | próby w spoczynku `off` 4, 4, 4 przy progu 3 | `mismatch off=4` (jak dziś) | — |
| DW-271 ruch z ręki | próby w spoczynku `off` 4 i 9 przy progu 3 (rozrzut 5 > 3) | `moving`, nie `mismatch` | — |
| DW-276 kontrola pozytywna | próbki: hover w 0,83 s, podgląd od 1,65 s, w ostatniej próbce `cardHovered` false | przejście (zatrzask hover i podgląd) | brak hover we wszystkich próbkach: problem „no hover”; brak podglądu: problem „no preview” |
| DW-276 próbka po zamknięciu | próbki od zamknięcia do ≥ 3 s, w jednej `previewOpen` true | problem z sekundą pierwszej próbki | punkt CSS poza widokiem strony: problem „not measured” |
| DW-291 shell na wierzchu | `foregroundChanged owner=shell` w oknie skanu, bez `ShowShell` | licznik `shellForeground` 1, problem kontroli | — |
| DW-293 budżet | `foregroundSettleMs` 300 / 2000 / brak | 1500 / 3200 / 1500 ms | wartość spoza 100–2000: wartość domyślna 300 |
| DW-298 pas | `$bandFirst` poza `[rect.Left, clip.Left)` | problem „not in the inset band” | — |
| DW-298 ponowne otwarcie | punkt kursora poza prostokątem ponownie otwartego okna | podkrok N/A z powodem (kod 2), bez „clip did not engage” | — |
| DW-238 późny autofokus | `oskOpened` przybywa 0,7 s po migawce | czekanie do 1 s bez zmiany licznika, potem `Close-OskByBack`, nota `late autofocus` | brak ciszy w 6 s: problem z liczbą otwarć |
| DW-272/302 keydown | `keydown` x2 w kroku 8, 14, 16, 1b albo 3 | problem z rozbiciem i pochodzeniem (`product`, `text`, `device`) i rekord `page-keys` | brak `keys` w faktach: sama liczba z dopiskiem `no key list` |
| DW-280 krótkie przytrzymanie | przycisk na „Usuń” `(repeatIntervalMs+longPressMs)/2` ms | jedno usunięcie, bez wpisu `hold` | — |

</intent-contract>

## Code Map

- `tools/check-osk-netflix.ps1` -- opis kroków 24–126 (aktualizować); `param` 171–; `Problem` 297, `Enter-Step` 303 (dodać `$stepStarts` w kształcie z `check-netflix-dpad.ps1:216,381`); dot-source `helpers.ps1`/`page-expressions.ps1` 323–327 (tylko `-Target web`), `foreground.ps1`/`moonlight-ui.ps1` 313–320; wartości progów z `input.json` 357–361 (`$LongPressMs`, `$RepeatIntervalMs`, `$MaxHoldDeletions`); `Get-PageKeydown` 559; `Wait-OskClosed` 661, `Complete-BackShellCheck` 738, `Assert-NoShellAfterBack` 746 (stałe 1500 ms); `Get-CursorDrift` 793, `Get-CssPointFacts` 835 (wyrażenie JS: dodać `inView`), `Get-ClipEngagement` 851, `Assert-CursorStill` ~874, `Get-GalleryCardRects` 878, `Find-CardPointUnder` 887, `Test-InRect` 915, `Measure-CenterLanding` 923, `Measure-EdgeLanding` 943, `Format-LandingAttempts` 968, `Install-ClickRecorder` 973, `Get-ClickCount` 979, `Move-CursorIntoCorner` 984; `Invoke-MouseHold` 518 (`-WhileHeld`), `Press-OskKey` 527, `Invoke-OskWalk` 540; krok 1b 1073–1106 (`$bareKeydownBefore`), krok 3 1153–1172 (`$keydownBefore`); 4.0 pas 1191–1213; 4.5 zdjęcie zaczepu 1297–1331 (wzorzec `ClipCursor(0)` + `SetCursorPos`); 4.6 rogi 1333–1398 (decyzja inline 1376–1391); 4.7a/b/c 1400–1474; 4c 1540–1571 (`Send-Key -HoldMs`); krok 7 1996–2273: próbka po zamknięciu 2105–2150, runda `back` ponownego otwarcia 2197–2219 (`reopen-open-back` 2214), kontrola pozytywna 2228–2270 (warunek końca 2260, asercje 2263–2267); werdykt 2305–2367 (`$stepsNotApplicable` 268 daje kod 2).
- `tools/MediaStation.Checks.psm1` -- `Send-Key` 176; `Get-ShellAfterOskClose` 536–581 (`-WindowMs 1500`, zwraca `found, showShell, leftForeground`); `Resolve-CursorLanding` 584–611 (gałąź `mismatch` 602–604, komentarz 587–589); `Write-CheckConfig` ~928–936 (kopiuje `tools/samples/config/settings.json`, `foregroundSettleMs` 300).
- `tools/check-netflix-dpad.ps1` -- `param` 105–115; `Import-Module` 117–121, `Add-Type` ~176, DPI 198; `$ExcludedSteps = @()` 211 (DW-96 i DW-94 są `done`, nic nie jest wyłączone; nie dodawać drugiego przypisania, bo `check-dpad-verdict.ps1:172` je liczy); `$stepStarts` 216; `Enter-Step` 376–381; lista `$dpadFiles` 392–401; werdykt 523–565.
- `tools/check-netflix-dpad/helpers.ps1` -- `Install-Recorder` 265, `Get-PageFacts` 269, `Get-KeysBreakdown` 308, `Add-PageKeyTimes` 333, `Get-ForegroundTimeline` 348, `Get-MappedKeyCodes` 354, `Get-PageKeyOrigins` 369, `Assert-PageSilent` 422 (430–439: budowa komunikatu do wydzielenia). `web/page/drivers/netflix/check-recorder.test.ts` czyta ten plik.
- `tools/check-netflix-dpad/steps-11-search.ps1` -- `Get-OskOpen` 42–46, `Wait-OskOpen` 59, `Close-OskByBack` 67–87 (sen 1 s, jedno `Get-ShellAfterOskClose`), `Walk-RingToField` 89–107; 11d 220–225, 11f 260–261, 11g 332–343, 11h 414–437 (jedno `Get-OskOpen` ~423).
- `tools/check-netflix-dpad/steps-12-13-errors-back.ps1` -- 13c 193–235 (jedno `Get-OskOpen` po 1,5 s ~195, strzałki 210–218, OK 226, `Close-OskByBack` 231, Back 235).
- `tools/check-netflix-dpad/steps-08-10-keys-cursor-mouse.ps1:22,36`, `steps-14-watch-keys.ps1:503` (`Get-WatchProbe` daje tylko liczbę; licznik zerowany w 504), `steps-16-17-home-restart.ps1:88-92` -- problemy `the page saw keydown x<n>` bez rozbicia.
- `tools/check-run-entries.ps1` -- `Report` 99; przypadki `Get-ShellAfterOskClose` 287–350 (`Leak-Entries`, linie JSONL); `$landingCases` 355–377 (`A off drift`); wyciąganie funkcji z AST `check-osk-netflix.ps1` 412–420 i atrapy 423–426; `$loopCases` 429–438; opis 35–38.
- `tools/check-dpad-title-steps.ps1` -- `Get-FunctionText` 77–91 (wyciąga funkcje z `helpers.ps1`); przypadki pomocników 213, 281, 341.
- `tools/check-dpad-verdict.ps1`, `check-watch-keys-prompt.ps1` (dot-source całego `steps-14-watch-keys.ps1` z atrapami, 250), `check-dpad-login-step.ps1` (73–79) -- sprawdzić po przeniesieniu funkcji między plikami `check-netflix-dpad/`.
- `tools/check-checks-module.ps1:91` -- lista eksportów modułu (`$moved`); nowa funkcja modułu musi tam trafić.
- `tools/check-netflix-pause.ps1:96,673,1116,1130` -- wzorzec `-SelfTest` (wypis `ok`/`FAIL`, `SELFTEST PASS: N cases`).
- `src/MediaStation.Core/Orchestrator/BackPolicy.cs:36` (`PageAnswerTimeout` 500 ms), `src/MediaStation.Core/Config/Settings.cs:26` i `ConfigValidation.cs:557-579` (`ForegroundSettleMs` 300, 100–2000), `src/MediaStation.App/Platform/Window/Win32WindowManagerPort.cs:27` (`ReconcileIntervalMs` 500), `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:123,387` (`foregroundChanged` z `owner` `shell|app|foreign`) -- tylko do odczytu, źródło budżetu.
- `src/MediaStation.App/Shell/OskPanelModel.cs:36,179-230,302` -- długie OK na „Gotowe” nic nie robi, krótkie OK zamyka; tylko do odczytu.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-225 2331, DW-238 2483, DW-271 2859, DW-272 2869, DW-275 2899, DW-276 2909, DW-280 2952, DW-291 3076, DW-293 3096, DW-298 3148, DW-302 3193; konwencja: poprawiony = `status: done 2026-11-26` + `resolution`, odrzucony = `status: closed` + `resolution: odrzucone (...)`; wolne numery od DW-339.
- Linia bazowa „bez nowych porażek”: `check-netflix-dpad.ps1` zielona na master w odbiorze epic-osk runda 3, C2 (2026-11-23, `5e46b99`, `netflix-dpad-evidence-20261123-191012`, exit 0, kroki 1–17, nic wyłączone; `epic-osk/epic-osk-um760-acceptance-3.md:263`); `check-osk-netflix.ps1` zielona w 11.15 (`osk-netflix-evidence-20261126-163444`, exit 0) i w 11.16 czerwona tylko w kroku 7 `preview-control` (DW-276; przebiegi `200154`, `200620`, `201106` na `eab8af6`, `202856`). 10.12 nie ma przebiegu żadnej z tych kontroli (decyzja z briefu: ostatnia zielona na master).

## Tasks & Acceptance

**Execution:**
- [ ] `tools/MediaStation.Checks.psm1` -- (DW-271) w `Resolve-CursorLanding` `mismatch` tylko przy ≥ 2 próbach w spoczynku, których `off` różnią się najwyżej o `ThresholdPx`; inaczej `moving`; komentarz 587–589. (DW-291) `Get-ShellAfterOskClose` zwraca też `shellForeground`: liczba `foregroundChanged` z `data.owner -eq 'shell'` w tym samym zakresie skanu co `showShell`. (DW-293) nowa czysta `Get-ShellAfterBackBudgetMs -ForegroundSettleMs` = 500 (termin strony) + `ForegroundSettleMs` (100–2000, inaczej 300) + 500 (`ReconcileIntervalMs`) + 200 zapasu; eksport i wpis w `check-checks-module.ps1` -- jedno źródło reguł dla obu kontroli.
- [ ] `tools/check-netflix-dpad/helpers.ps1` -- (DW-272, DW-302) wydzielić z `Assert-PageSilent` funkcję `Get-PageKeysProblem -Step -Keydown -Facts [-Last n]`, która zwraca tekst problemu i pisze rekord `page-keys`; `Assert-PageSilent` ją woła bez zmiany swojego tekstu. (DW-238) przenieść tu `Get-OskOpen`, `Wait-OskOpen`, `Close-OskByBack` z `steps-11-search.ps1`; dodać czystą `Get-OskSettleDecision -Samples -QuietMs` (próbki `{atMs, opened, closed}` → `waiting|settled`, `open`) i `Wait-OskSettled -Step [-QuietMs 1000] [-Seconds 6]`: czeka na 1 s bez zmiany `oskOpened`, przy otwartej OSK pisze notę `late autofocus` i woła `Close-OskByBack`, najwyżej 3 razy, potem problem. (DW-291, DW-293) `Close-OskByBack` czeka budżet z `Get-ShellAfterBackBudgetMs` (z `foregroundSettleMs` konfiguracji kontroli) zamiast 1 s, woła `Get-ShellAfterOskClose -WindowMs <budżet>` i zgłasza problem także przy `shellForeground -gt 0`.
- [ ] `tools/check-netflix-dpad/steps-11-search.ps1`, `steps-12-13-errors-back.ps1` -- (DW-238) `Wait-OskSettled` na początku `Walk-RingToField`, w miejscu jednych odczytów `Get-OskOpen` w 11h (~423) i 13c (~195), przed strzałkami 13c (210) i przed Back 13c (235); usunąć przeniesione definicje -- późne `oskOpened` nie kradnie strzałek ani Back.
- [ ] `tools/check-netflix-dpad/steps-08-10-keys-cursor-mouse.ps1`, `steps-14-watch-keys.ps1`, `steps-16-17-home-restart.ps1` -- (DW-272) problemy `the page saw keydown x<n>` przez `Get-PageKeysProblem`: krok 8 z ostatnimi `$rawKeydown` klawiszami faktów, krok 14 z `Get-PageFacts` przed zerowaniem licznika (zachować dopisek `for $dispatchedHere trustedKeyDispatched`), krok 16 z `$finalFacts`.
- [ ] `tools/check-netflix-dpad.ps1` -- `[switch]$SelfTest` z `.PARAMETER` i gałęzią przed linią 117 (lista skryptów w Always); `$dpadFiles` bez zmian albo z poprawioną listą, jeśli przeniesienie tego wymaga; opis kontroli: DW-238, DW-272 i to, że `$ExcludedSteps` jest pusta.
- [ ] `tools/check-osk-netflix.ps1` -- (a) `Enter-Step` zapisuje `$stepStarts`; (DW-302) kroki 1b i 3 przy `keydown` > 0 dają problem przez `Get-PageKeysProblem` (rozbicie, pochodzenie, `page-keys`). (b) (DW-298) 4.0: problem, gdy `$bandFirst` nie leży w `[rect.Left, clip.Left)` albo poza `rect` (czysta `Test-InInsetBand`); runda `back`: `Test-InRect $reopenFrom $reopenPanel.rect` przed asercją zaczepu, poza oknem = podkrok N/A przez `$stepsNotApplicable` z powodem, bez „clip did not engage”. (c) (DW-275) decyzja rogu 4.6 jako czysta `Get-CornerClickProblems` (rekord rogu → problemy), krok woła ją bez zmiany tekstów. (d) (DW-280) nowe podkroki: 4.7d OK trzymane `LongPressMs+300` na „Gotowe” (dojście `Invoke-OskWalk`, `Send-Key -HoldMs`, powrót fokusu) — oczekiwania jak 4.7b; 4.7e przycisk na „Usuń” w serii, w `-WhileHeld` zdjęcie zaczepu i kursor poza okno (wzorzec 4.5), puszczenie poza oknem — po wyjściu najwyżej jedno usunięcie w ciągu `RepeatIntervalMs`, potem żadnego, strona bez kliku, zaczep wraca po powrocie kursora; 4.7f przycisk na „Usuń” `[int](($RepeatIntervalMs+$LongPressMs)/2)` ms — dokładnie jedno usunięcie, bez wpisu `hold`; decyzje jako czyste funkcje. (e) (DW-276) próbka po zamknięciu: od `Wait-OskClosed` do ≥ 3 s fakty punktu kursora co ≤ 150 ms (rekordy `cursor-after-<runda>-sample`), czysta `Get-AfterCloseSampleProblems` zgłasza pierwszą próbkę z `previewOpen` albo `cardHovered` true; dryf, flagi i sprawdzenia ringu zostają; `Get-CssPointFacts` dodaje `inView`, a próbka poza widokiem daje problem „not measured”. (f) (DW-276) kontrola pozytywna: zatrzask `hoverSeen` i `previewSeen` po wszystkich próbkach, koniec pętli przy obu albo po 4 s, czysta `Get-PreviewControlProblems -Wake -Samples` (te same pięć tekstów; „no hover” tylko gdy żadna próbka nie miała hover). (g) (DW-291, DW-293) `Assert-NoShellAfterBack` z budżetem `Get-ShellAfterBackBudgetMs` i problemem przy `shellForeground`. (h) `[switch]$SelfTest` jak w Always; opis kroków 24–126 i tytuły podkroków.
- [ ] `tools/check-run-entries.ps1` -- przypadki zielony i czerwony: `dw271-*` (rozrzut 5 → `moving`, stały 4 → `mismatch`; istniejące `landing-*` i `loop-*` bez zmiany wyniku), `dw291-*` (`foregroundChanged owner=shell` w oknie liczony, `owner=app` i poza oknem nie), `dw293-*` (budżet 300/2000/brak/spoza zakresu), `dw275-*`, `dw276-*` (sekwencja z 11.16 przechodzi; brak hover; brak podglądu; podgląd po 1,2 s w próbce po zamknięciu; poza widokiem), `dw280-*`, `dw298-*`; funkcje z `check-osk-netflix.ps1` wyciągane z AST jak dziś; opis 35–38.
- [ ] `tools/check-dpad-title-steps.ps1` -- wyciągnąć nowe funkcje z `helpers.ps1`; przypadki `dw272-*`/`dw302-*` (`Get-PageKeysProblem`: klawisz z mapy produktu, klawisz urządzenia, brak listy klawiszy) i `dw238-*` (`Get-OskSettleDecision`: zmiana 0,5 s temu → `waiting`; 1 s ciszy z otwartą → `settled open`; zamknięta → `settled`).
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- 11 wpisów: status i `resolution` z rozstrzygnięciem z Design Notes, nazwą przypadku `-SelfTest` i `[ticket 11.17]`, linia `Update 2026-11-26 ... ran on <maszyna>`. Nowe ustalenie poza zakresem dostaje wpis od DW-339.

**Acceptance Criteria:**
- Given gałąź po zmianie, when `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` i `tools/check-netflix-dpad.ps1 -SelfTest` oraz to samo pod `pwsh -NoProfile -File`, then każde kończy się kodem 0, wypis wymienia dla każdego poprawionego wpisu (DW-238, DW-271, DW-272, DW-275, DW-276, DW-280, DW-291, DW-293, DW-298, DW-302) co najmniej jeden przypadek zielony i jeden czerwony jako `ok`, a w czasie przebiegu nie startuje żaden proces `MediaStation` ani `msedge` i skrót `config\` użytkownika się nie zmienia.
- Given tymczasowo odwrócona decyzja jednej poprawionej funkcji (np. `Resolve-CursorLanding` bez warunku rozrzutu), when `-SelfTest`, then kod 1 i `FAIL` przypadku tego wpisu (zmiana cofnięta przed commitem).
- Given plan po budowie, when czyta się `## Implementation Notes`, then każdy z 11 wpisów rejestru ma jedno zdanie: poprawiony z nazwą przypadku `-SelfTest` albo odrzucony z powodem, zgodnie z rejestrem.
- Given kontrole na żywo na HEAD gałęzi (etap E2E), when przebiegi z listy E2E, then brak porażek spoza linii bazowej: `check-osk-netflix.ps1` exit 0 (albo 2 tylko z zapisanym powodem N/A podkroku `reopen-open-back`), bez wyłączeń poza jawnie nazwanym niestałym `keydown` w 1b albo 3 (DW-302), z krokiem 7 `preview-control` bez problemu; `check-netflix-dpad.ps1` exit 0, kroki 1–17, `$ExcludedSteps` pusta.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Rozstrzygnięcia wpisów rejestru (2026-11-26 (auto), Plan 11.17):
- **DW-225** odrzucony: runner `tools/osk-overlay-probe/run.mjs` nie ma użytkownika od 8.4 (kontrola OSK mierzy M1–M4 i M6 sama), a dowód 8.1 zostaje ważny; punkty 1, 3, 6, 7b, 8 i 9 zmieniają semantykę pomiaru (punkt 6 zmieniłby wynik dowodu `webview2` M2) albo wymagają żywego przebiegu sondy. Przy ponownym użyciu runnera wpis wraca jako nowy z tą listą.
- **DW-238** poprawiony: `Wait-OskSettled` przed każdym przejściem ringu do pola i przed Back w 11 i 13c.
- **DW-271** poprawiony: `mismatch` wymaga zgodnych `off` prób w spoczynku (deterministyczny rozjazd), inaczej `moving`.
- **DW-272** poprawiony: kroki 8, 14 i 16 przez `Get-PageKeysProblem`.
- **DW-275** poprawiony fixture'em, przebieg na kodzie bez poprawki odrzucony: od 8.22 róg zaczepu leży w zaokrąglonym regionie i klik trafia w margines panelu, więc na żywo klik w rogu prostokąta poza regionem nie jest osiągalny także na starym kodzie; bramkę na prawdziwym oknie pokrywa `OskWindowCornerClickTests`. Czerwony fixture (`pageClicks 1`, rejestrator `-1`) dowodzi, że decyzja kroku 4.6 wykrywa klik, który dotarł do strony.
- **DW-276** poprawiony w części pomiaru, krok 7 nie jest wyłączany: czerwień 11.16 to pomiar (w 11.16 hover był w 0,83 s, podgląd od 1,65 s, ale modal podglądu zasłania kartę, więc `elementFromPoint` nie trafia w kartę, a pętla sądzi tylko ostatnią próbkę); zatrzask to naprawia bez łagodzenia reguły. Próbka po zamknięciu staje się serią do ≥ 3 s, punkt 4 rejestru (punkt CSS poza widokiem) daje problem. Odrzucone z powodem: zamknięcie z poruszanym kursorem i przywrócenie kursora po ponownym otwarciu (od 8.23 produkt ani nie odsuwa, ani nie przywraca kursora; ruch kursora przy zamkniętej OSK zgodnie budzi stronę, więc nie ma reguły do zmierzenia), punkt 3 (`Wait-OskClosed -Reason done` już dowodzi, że zamknęło „Gotowe”), punkt 5 (`handleZero` jest asertowane, `cursorFlags` tylko zapisywane), punkt 6 (parkowania w rogu monitora nie ma od 8.23).
- **DW-280** poprawiony: podkroki 4.7d, 4.7e, 4.7f. Gdy 4.7e jest czerwony na żywo przy zielonych testach okna (`OskWindowHitTestTests`), E2E zapisuje to jako nowy wpis produktu (od DW-339), a kontrola zostaje.
- **DW-291** poprawiony: licznik `shellForeground`. Normalny Back nad Netflixem nie zmienia pierwszego planu (okno OSK nie aktywuje się), więc fałszywej czerwieni się nie oczekuje; E2E ją sprawdza. Jeśli zielony przebieg bazowy ma `foregroundChanged owner=shell` w oknie skanu (odczyt logu `%LOCALAPPDATA%\MediaStation\logs` z przebiegów linii bazowej), dev zostawia licznik tylko w rekordzie i odrzuca wpis z tym dowodem.
- **DW-293** poprawiony: budżet z `foregroundSettleMs` konfiguracji kontroli; przy domyślnych 300 ms to dalej 1500 ms, więc koszt Back się nie zmienia.
- **DW-298** poprawiony: pas wcięcia i punkt w ponownie otwartym oknie.
- **DW-302** poprawiony diagnozą: kroki 1b i 3 dają rozbicie i pochodzenie klawiszy; powtórzenia biegną w E2E (dwa przebiegi pod rząd). Przyczyny nie zgaduje się w kodzie.
- **DW-96** (brief): wyłączenie kroku 5 nie istnieje od 7.27 (DW-94 i DW-96 `done`, `$ExcludedSteps = @()`), więc przebieg na żywo liczy wszystkie kroki 1–17; linia bazowa C2 też była bez wyłączeń.

`-SelfTest` przez procesy potomne, nie dot-source: skrypty samotestu definiują własne atrapy (`Get-State`, `Problem`, `Get-RunEntries`), które w jednej sesji by się nadpisały. Funkcje kontroli zdefiniowane w skrypcie po gałęzi `-SelfTest` nie są potrzebne w tym procesie, bo `check-run-entries.ps1` wyciąga je z AST.

## Verification

**Commands:**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1 -SelfTest` i `... tools/check-netflix-dpad.ps1 -SelfTest` -- exit 0, przypadki `dw*` zielony i czerwony `ok`.
- `pwsh -NoProfile -File tools/check-osk-netflix.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-netflix-dpad.ps1 -SelfTest` -- exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-dpad-verdict.ps1`, to samo dla `check-watch-keys-prompt.ps1`, `check-dpad-title-steps.ps1`, `check-dpad-login-step.ps1` -- każde exit 0 (merge check).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `... tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- każde exit 0.
- W `web/`: `npm run contracts`, potem `npm test` -- exit 0 (testy czytają `helpers.ps1` i `page-expressions.ps1`); `npm ci` tylko przy zmianie `package-lock.json` (nie powinno jej być).
- `dotnet test MediaStation.slnx` -- 0 błędów (merge check; testy zależne od pulpitu mogą paść, gdy ktoś używa pulpitu: zapisać i iść dalej).
- Parser `[System.Management.Automation.Language.Parser]::ParseFile` pod 5.1 i 7 na każdym zmienionym `tools/**/*.ps1` i `*.psm1` -- 0 błędów.
- `git diff --stat 8af0c8ddc5124a47f4233cd7f8d24ae67345168f -- src/ web/ tools/osk-overlay-probe/` -- puste.
- Dowód czerwieni: jedna tymczasowo odwrócona decyzja daje `-SelfTest` exit 1 (zapisać nazwę przypadku), zmiana cofnięta.

**E2E (fp-e2e stage):**
- Przed i po każdym przebiegu skrót `%LOCALAPPDATA%\MediaStation\config\` użytkownika (bez zmian). Konto Netflix jak dziś (kopia profilu, kafelek 1, własny `cdpPort`); bez innych `check-browserhost-*` (DW-322).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (domyślne `-Target web`) dwa razy pod rząd -- oba exit 0 i `VERDICT PASS` (kod 2 tylko z N/A podkroku `reopen-open-back` i zapisanym powodem), bez innych wyłączeń; krok 7: `preview-control` bez problemu (rekord z `hoverSeen` i `previewSeen` true), rekordy `cursor-after-done-sample` i `cursor-after-back-sample` obejmują ≥ 3 s po zamknięciu bez `previewOpen` ani `cardHovered`; rekordy 4.7d, 4.7e, 4.7f bez problemu; 4.0 bez problemu pasa. Problem tylko w 1b albo 3 (`keydown`, DW-302) to znany niestały: wyłączony jawnie z werdyktu z nazwą kroku i DW-302, jego rekord `page-keys` (rozbicie, pochodzenie) przepisany do werdyktu, i trzeci przebieg; każdy inny problem to porażka. Podkrok `reopen-open-back` N/A (kod 2) tylko z zapisanym powodem.
- `tools/check-netflix-dpad.ps1` -- exit 0, kroki 1–17, `$ExcludedSteps` pusta; noty `late autofocus` (jeśli są) z zamknięciem przez Back; brak problemu `shellForeground`.
- `tools/check-osk-netflix.ps1 -Target foreground` -- exit 0 albo 2 tylko z F5 N/A jak w 11.7 (`managed=false`); regresja `Enter-Step` i wspólnych funkcji.
- Best-effort: `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` -- exit 0; brak klienta = N/A z powodem.
- Linia bazowa: `check-netflix-dpad.ps1` z 2026-11-23 (C2, `netflix-dpad-evidence-20261123-191012`), `check-osk-netflix.ps1` z 11.15 (`osk-netflix-evidence-20261126-163444`); krok 7 z 11.16 (DW-276) nie jest już wyłączony.

## Auto Run Result

Status: ready-for-dev (plan, `Halt after planning.`), 2026-11-26, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Route `full` (pinned), risk `medium` (wpis: `low`; podniesione, bo zmiana dotyka dwóch bramek regresji i wspólnego modułu kontroli). Ticket z drzewa: `tickets.py find _bmad-output/initiative-mediastation-mvp 11.17`. Plan przekracza 1600 tokenów (`oversized`).

Najważniejsze ustalenia badania:
- Żadna z dwóch kontroli nie ma dziś `-SelfTest`; plan dodaje przełącznik, który uruchamia istniejące skrypty samotestu jako procesy potomne (wzorzec wypisu z `check-netflix-pause.ps1`).
- Krok 7 `preview-control` jest czerwony przez pomiar, nie produkt: hover i podgląd występują, ale pętla sądzi tylko ostatnią próbkę, a modal podglądu zasłania kartę. Plan naprawia pomiar zatrzaskiem (DW-276), krok nie jest wyłączany.
- `$ExcludedSteps` w `check-netflix-dpad.ps1` jest pusta od 7.27 (DW-94 i DW-96 `done`), więc „krok 5 wyłączony przez DW-96” z `verify` wpisu jest nieaktualne; przebieg liczy kroki 1–17.
- 10.12 nie ma przebiegu żadnej z tych kontroli; linia bazowa to ostatnia zielona na master (D-pad: 2026-11-23, C2; OSK: 11.15, a 11.16 czerwony tylko w kroku 7).
- Rozstrzygnięcia: poprawione DW-238, DW-271, DW-272, DW-275 (fixture), DW-276 (pomiar), DW-280, DW-291, DW-293, DW-298, DW-302 (diagnoza); odrzucony DW-225 (runner bez użytkownika od 8.4, zmiany wymagają żywej sondy) oraz części DW-275 i DW-276 z powodami w Design Notes.
