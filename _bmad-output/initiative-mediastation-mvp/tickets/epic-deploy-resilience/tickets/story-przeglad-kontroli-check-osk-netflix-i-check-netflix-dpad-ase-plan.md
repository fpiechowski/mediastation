---
title: 'Przegląd kontroli check-osk-netflix i check-netflix-dpad: asercje kursora i zamknięcia, okna oczekiwania, niestały keydown i nowe pola z 8.19'
type: 'chore'
ticket: 17
created: '2026-11-26'
status: 'built'
baseline_revision: '8af0c8ddc5124a47f4233cd7f8d24ae67345168f'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Próbkowanie punktu pod kursorem co 100 ms (`elementFromPoint` z wyłączonymi arkuszami) mogłoby samo wywołać hover i dać fałszywą czerwień.
    evidence: |-
      Rozstrzygnie E2E: przebiegi kroku 7 bez próbkowania (11.16) i z nim; hover w próbce po zamknięciu bez `cardHovered` w kontrolce pozytywnej wskazałby sondę.
    location: >-
      tools/check-osk-netflix.ps1 (Measure-AfterCloseSamples)
    severity: medium (unverified)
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
- Given plan po budowie, when czyta się `## Implementation Notes

Maszyna budowy: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-26. Etap dev, bez przebiegów na żywo (należą do E2E).

Rozstrzygnięcie każdego wpisu rejestru (jedno zdanie; wpisy w `deferred-work.md` mają `resolution` z tym samym tekstem):
- **DW-225** odrzucony: runner `tools/osk-overlay-probe/run.mjs` nie ma użytkownika od 8.4, a zmiany wymagają żywej sondy; wpis zamknięty (`status: closed`).
- **DW-238** poprawiony: `Wait-OskSettled` z czystą `Get-OskSettleDecision`; `-SelfTest`: `dw238-*` (6 przypadków decyzji i 5 przebiegów `Wait-OskSettled` na atrapach: cisza, późne otwarcie zamykane raz, `-NoClose`, trzy zamknięcia i problem, licznik bez ciszy).
- **DW-271** poprawiony: `Resolve-CursorLanding` daje `mismatch` tylko dla zgodnych prób w spoczynku; `-SelfTest`: `dw271-*` (6).
- **DW-272** poprawiony: kroki 8, 14 i 16 przez `Get-PageKeysProblem`; `-SelfTest`: `dw272-*` (2).
- **DW-275** poprawiony fixture'em (przebieg na kodzie bez poprawki odrzucony, bo od 8.22 klik w rogu nie dociera do strony także na starym kodzie): `Get-CornerClickProblems`; `-SelfTest`: `dw275-*` (7, w tym czerwony `pageClicks 1`).
- **DW-276** poprawiony w części pomiaru, krok 7 nie jest wyłączony: zatrzask `Get-PreviewControlProblems` i seria próbek po zamknięciu `Get-AfterCloseSampleProblems` (z `inView`); odrzucone z powodem: zamknięcie z poruszanym kursorem, przywrócenie kursora, punkty 3, 5 i 6 rejestru (Design Notes); `-SelfTest`: `dw276-*` (15, w tym przebieg z 11.16).
- **DW-280** poprawiony: podkroki 4.7d, 4.7e, 4.7f z czystymi `Get-DoneHoldProblems`, `Get-SeriesExitProblems`, `Get-ShortHoldProblems`; `-SelfTest`: `dw280-*` (13).
- **DW-291** poprawiony: `shellForeground` w `Get-ShellAfterOskClose`; dowód z logów linii bazowej: 0 w 14 przebiegach (D-pad 2026-11-23, kontrole OSK 2026-11-23 i 2026-11-26), więc bez fałszywej czerwieni; `-SelfTest`: `dw291-*` (5).
- **DW-293** poprawiony: `Get-ShellAfterBackBudgetMs` i `Read-ForegroundSettleMs`; `-SelfTest`: `dw293-*` (10, w tym odczyt stałych 500 ms ze źródeł produktu).
- **DW-298** poprawiony: `Test-InInsetBand` w 4.0 i `Get-ReopenClipVerdict` w `reopen-open-back` (N/A z powodem, kod 2); `-SelfTest`: `dw298-*` (9).
- **DW-302** poprawiony diagnozą: `Get-PageKeysProblem` w krokach 1b i 3, `Enter-Step` kontroli OSK zapisuje `$stepStarts`; `-SelfTest`: `dw302-*` (3); przyczyny niestałego `keydown` nie zgaduje się, powtórzenia biegną w E2E.

Odstępstwa od planu (bez zmiany sensu):
- `Get-OskOpen`, `Wait-OskOpen`, `Close-OskByBack` oraz nowe `Get-OskSettleDecision` i `Wait-OskSettled` zostają w `steps-11-search.ps1`, nie trafiają do `helpers.ps1`: `check-dpad-verdict.ps1` (`split-files`) dopuszcza 600 linii na plik, a `helpers.ps1` ma 598 z `Get-PageKeysProblem`. `Get-OskOpen` usunięte (po zmianie nikt go nie woła). Funkcje biorą się z `steps-11-search.ps1` w `check-dpad-title-steps.ps1`.
- `-SelfTest` obu kontroli woła jeden nowy skrypt `tools/run-check-selftests.ps1` (procesy potomne tego samego hosta, wypis `ok`/`FAIL`, kod 0 tylko gdy wszystkie dały 0 i każdy pokazał przypadki), zamiast dwóch kopii pętli.
- Nowy podkrok 4.7d (klawiaturą) stoi po asercjach M4, bo jego klawisze to Actions klawiatury, które M4 liczy (`oskActionApplied`); 4.7e i 4.7f stoją po 4.7c.
- `Get-ShellAfterBackBudgetMs` = 500 + `foregroundSettleMs` (100–2000, inaczej 300) + 500 + 200; `Read-ForegroundSettleMs` czyta `settings.json` z `config\` użytkownika tylko do odczytu.
- Pliki `tools/*.ps1` zachowują CRLF; Edit narzędzia agenta zamienia CRLF na LF, więc końce linii przywrócono po zmianach (`git diff` pokazuje tylko zmienione linie).

Weryfikacja (UM760, 2026-11-26):
- `check-osk-netflix.ps1 -SelfTest`: 5.1 i pwsh 7, kod 0 (246 przypadków w 2 skryptach); `check-netflix-dpad.ps1 -SelfTest`: 5.1 i pwsh 7, kod 0 (334 przypadki w 5 skryptach). Nie startuje `MediaStation` ani `msedge`, nie dotyka `config\`.
- Dowód czerwieni: bez warunku rozrzutu w `Resolve-CursorLanding` `check-osk-netflix.ps1 -SelfTest` daje kod 1 i `FAIL` dla `dw271-offsets-at-rest-that-differ-are-moving`, `dw271-spread-over-the-threshold-is-moving`, `dw271-edge-gaps-that-differ-over-one-px-are-moving`; zmiana cofnięta (zielony po cofnięciu).
- Merge checks: `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-checks-module` (5.1 i pwsh), `check-run-entries` (5.1 i pwsh): kod 0. `web/`: `npm ci`, `npm run contracts`, `npm test`: 53 pliki, 2062 testy, kod 0. `dotnet test MediaStation.slnx`: 5381 testów, 0 niepowodzeń, 1 pominięty.
- Parser 5.1 i 7 na zmienionych `tools/**/*.ps1` i `*.psm1`: 0 błędów; pliki ASCII. `git diff --stat 8af0c8d -- src/ web/ tools/osk-overlay-probe/`: puste.
- Audyt macierzy: każdy wiersz macierzy ma przypadek `-SelfTest` (DW-271 `dw271-*`, DW-276 `dw276-control-the-run-of-11-16-passes` i `dw276-after-close-*`, DW-291 `dw291-*`, DW-293 `dw293-budget-*`, DW-298 `dw298-*`, DW-238 `dw238-*`, DW-272/302 `dw272-*` i `dw302-*`, DW-280 `dw280-*`); wiersz „DW-275 kontrola pozytywna” to `dw275-*`.

## Plan Change Log

- 2026-11-26 (auto), Dev 11.17 próba 2 (po E2E próba 1, `fail`): 4.7e wyszedł czerwony na żywo i przyczyną jest produkt (nowy wpis DW-339). Zmiana wobec zakazu „bez wpisu w `$ExcludedSteps`” z Intent: kontrola OSK nie ma listy wyłączeń, a AGENTS.md („Acceptance and verification”) każe wyłączyć znany czerwony krok jawnie, z nazwą kroku i wpisem DW. Dostaje więc nazwany mechanizm `Add-KnownRed` (linia `KNOWN RED (DW-339)`, rekord `known-red`, lista `knownRed` w podsumowaniu, bez wpływu na kod wyjścia), a `-StrictKnownRed` robi z niego problem. Wyłączona jest tylko część produktu (seria po wyjściu kursora i po puszczeniu poza oknem); seria niebiegnąca, niezalogowane kasowanie i klik strony zostają problemami kontroli. `$ExcludedSteps` kontroli D-pad dalej pusta. Wyłączenie jest jawne, nie łagodzi asercji: `Get-SeriesExitProblems` zwraca jak dotąd wszystkie problemy, a `Get-SeriesExitFindings` dzieli je na `problems` i `productGap`.

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 29 findings — high 0, medium 4, low 20, false 4, maybe-false 1
- findings:
  - `[false]` `[reject]` Blind: `Get-PageKeysProblem` może nie istnieć w kontroli OSK — kontrola OSK dot-sourcuje `check-netflix-dpad/helpers.ps1` (jej `Get-PageFacts` zwraca `keys`, `keyTimes`, `keyCodes`), więc funkcja i jej zależności są w zakresie.
  - `[low]` `[patch]` Blind: krok 14 czyta fakty drugi raz bez `-Last` — jeden odczyt `$watchFacts`, `Keydown` z tych samych faktów.
  - `[low]` `[patch]` Blind: `Get-PageKeysProblem` filtruje `null` z trzech list osobno — listy bez filtra, tylko `null` na całej liście znaczy pustą.
  - `[low]` `[patch]` Blind: `run-check-selftests.ps1` pada na stderr dziecka pod 5.1 i przepuszcza 0 przypadków — `$ErrorActionPreference = 'Continue'` i `FAIL` dla skryptu bez przypadku `PASS`.
  - `[medium]` `[patch]` Blind: dziura w próbkach po zamknięciu między dwoma wołaniami `Measure-AfterCloseSamples` — jedno ciągłe okno do 3 s, sprawdzenia i zrzut po nim; `Get-AfterCloseSampleProblems` zgłasza przerwę większą od 500 ms (`dw276-after-close-a-gap-in-the-samples`). Stoper startuje po `Wait-OskClosed`, co opisuje komentarz kroku.
  - `[maybe-false]` `[defer]` Blind: sonda `elementFromPoint` co 100 ms mogłaby sama wywołać hover — rozstrzygnie E2E (brak `cardHovered` w przebiegach bez zamknięcia); wpis w `deferred`.
  - `[false]` `[reject]` Blind: `Get-DoneHoldProblems` rozszerza warunek zamknięcia — `close` jest wpisem enum; w PowerShell `'done' -eq $true` i `$null -ne 'done' -and 'done' -ne $false` dają to samo co stary warunek, więc 4.7b nie zmienia wyniku.
  - `[low]` `[patch]` Blind: `Wait-OskSettled` bez testów — pięć przypadków `dw238-wait-*` na atrapach `Get-Count` i `Close-OskByBack`.
  - `[low]` `[patch]` Blind: stałe 500 ms budżetu bez przypięcia do produktu — przypadek `dw293-budget-constants-match-the-product` czyta `BackPolicy.cs` i `Win32WindowManagerPort.cs`. Różnica w czasie snu (cały budżet w D-padzie) odrzucona: koszt około 0,5 s na Back.
  - `[low]` `[reject]` Blind: próg 1 px krawędzi i rozrzut `moving` — decyzja planu (rozrzut prób w spoczynku względem progu), przypadek `dw271-edge-gaps-that-differ-over-one-px-are-moving` ją zapisuje; E2E pokaże, czy próg trzeba zmienić.
  - `[low]` `[reject]` Blind: punkt poza widokiem to problem (kod 1), nie N/A — plan i rejestr (DW-276 punkt 4) żądają problemu „not measured”; `MinSpanMs` działa po poprawce warunku końca próbnika.
  - `[false]` `[reject]` Blind: wpisy `done` bez dowodu na żywo — konwencja rejestru (11.16): `done` po budowie, E2E dopisuje; własność nie ginie.
  - `[low]` `[reject]` Blind: DW-225 zamknięty jako odrzucony zostawia luki w runnerze — lista jest w `resolution` wpisu i w Design Notes, runner nie ma użytkownika; ostrzeżenie w nagłówku `run.mjs` to zmiana `tools/osk-overlay-probe/`, którą plan wyklucza.
  - `[low]` `[patch]` Edge: licznik kliknięć 4.7e bez sprawdzenia rejestratora — problem przy `-1`; `mouseup` bez `mousedown` nie daje kliknięcia, więc rejestrator tego nie liczy (odrzucone).
  - `[medium]` `[patch]` Edge: ostatnia próbka `t` poniżej 3000 ms daje fałszywe „samples stop” — pętla kończy się na `t` własnej próbki.
  - `[medium]` `[patch]` Edge: dziura między dwoma wołaniami próbnika — ten sam korzeń co wiersz 5 Blinda, patrz tam.
  - `[low]` `[reject]` Edge: stoper po `Wait-OskClosed`, nie po `oskClosed` — różnica to czas czekania na ukrycie okna; napisano w komentarzu, nie zmienia wyniku.
  - `[low]` `[patch]` Edge: `Invoke-MouseHold -WhileHeld` zostawia przycisk wciśnięty przy wyjątku — `try`/`finally` ze zwolnieniem przycisku.
  - `[low]` `[patch]` Edge: 4.7e mogło usunąć wszystkie dopisane znaki, 4.7f usuwa wtedy znak markera — dwa `p` przed 4.7f.
  - `[low]` `[reject]` Edge: `Resolve-CursorLanding` przy dwóch zgodnych i jednej odstającej próbie daje `moving` — zgodnie z planem (rozrzut wszystkich prób w spoczynku).
  - `[false]` `[reject]` Edge: filtr `$cornerApplied` z `close -eq $true` nie liczy enum — `'done' -eq $true` jest prawdą w PowerShell, filtr działa jak przed zmianą.
  - `[low]` `[patch]` Edge: krok 14, dwa odczyty — patrz wiersz 2 Blinda.
  - `[low]` `[patch]` Edge: problem „did not settle” bez liczników — dopisane `oskOpened` i `oskClosed` na końcu.
  - `[low]` `[patch]` Edge: runner `-SelfTest` pod 5.1 — patrz wiersz 4 Blinda.
  - `[low]` `[patch]` Gap: `Wait-OskSettled` bez testu — patrz wiersz 8 Blinda.
  - `[low]` `[patch]` Gap (inne): `Get-OskOpen` nieużywane — usunięte.
  - `[medium]` `[patch]` Gap (inne): dziura w próbkach między wołaniami — patrz wiersz 5 Blinda.
  - `[low]` `[reject]` Gap (inne): powtórzony powód N/A — jeden podkrok na rundę `back`, powód pojawia się raz na przebieg.
  - `[low]` `[patch]` Gap (inne): krok 14, dwa odczyty — patrz wiersz 2 Blinda.
- Intent Alignment Auditor: raport opisowy bez ustaleń; rozbieżności powierzchni (żywe przebiegi i okablowanie nietestowane przez `-SelfTest`) są zadaniem etapu E2E planu.

### 2026-11-26 — Review pass (Dev próba 2, delta od 2cef60f: kontrola 4.7e, `Add-KnownRed`, DW-339; poprzedni przebieg przeglądu obejmował resztę diffu)
- verdicts: 16 grouped findings (rows join the same claim of several lenses) — high 0, medium 2, low 14, false 0, maybe-false 0; patched 9 (medium 2), rejected 7
- findings:
  - `[medium]` `[patch]` Verification gap: trasowanie `problems` do `Problem` i `productGap` do `Add-KnownRed` bez testu, edycja kroku mogłaby zapisać błąd kontroli jako czerwień produktu — funkcja `Add-SeriesExitFindings` (jedno miejsce), przypadki `dw339-routing-*`.
  - `[medium]` `[patch]` Edge: licznik z logu i długość pola czytane jedno po drugim, przy serii biegnącej dalej (stan DW-339) różnica o jedno kasowanie dawała fałszywy problem „lost N but M logged” — liczba utraconych znaków nie jest sądzona, gdy `productGap` niepusty (`dw339-series-gap-with-a-deletion-between-the-reads-is-no-check-problem`).
  - `[low]` `[patch]` Verification gap, Blind: `Get-SeriesExitProblems` martwy w skrypcie, a przypadki `dw280-series-*` przechodziły dla obu list — funkcja usunięta, przypadki na `Get-SeriesExitFindings` (`productGap` dla wyjścia i puszczenia, `problems` dla reszty), dodany przypadek puszczenia.
  - `[low]` `[patch]` Edge: `LengthBefore` 0 liczone jako pole opróżnione — warunek `-gt 0`, przypadek `dw339-series-an-empty-field-before-...`.
  - `[low]` `[patch]` Edge, Blind: seria może zabrać znacznik (16 znaków dopełnienia to cienki margines) — po serii problem, gdy pole krótsze od znacznika; komentarz „cannot empty” zmieniony na „should not reach”.
  - `[low]` `[patch]` Blind, Edge, Verification gap: zdanie `VERDICT PASS` nie mówiło o czerwieni — `VERDICT PASS with N KNOWN RED (listed above)`.
  - `[low]` `[patch]` Blind: komentarz podawał przyczynę (`MouseLeave`, `Up`) jako fakt — zapisane jako podejrzenie, z zastrzeżeniem o syntetycznym wejściu i czasie puszczenia z kodu kontroli.
  - `[low]` `[patch]` Blind, Verification gap: blok przypadków `Add-KnownRed` zostawiał `Problem`, `$problems`, kontekst modułu i `EvidenceJsonl` — blok w zasięgu potomnym, kontekst wyzerowany.
  - `[low]` `[patch]` Blind: severity DW-339 `medium` bez uzasadnienia przy „rzadkim przypadku” — uzasadnienie w polu `severity`.
  - `[low]` `[reject]` Blind, Edge: znany czerwony filtr łapie każdą serię po wyjściu, także z innej przyczyny — objaw jest definicją DW-339, rozróżnienie przyczyn wymaga logu okna; `-StrictKnownRed` jest bramką do czasu poprawki produktu, a podsumowanie i linia `KNOWN RED` zostają.
  - `[low]` `[reject]` Blind, Edge, Intent: zmiana wzgl. „bez wyłączeń/łagodzenia” — Plan Change Log opisuje decyzję: wyłączona jest tylko część produktu, jawnie i z wpisem DW, reszta 4.7e gra; zgodnie z AGENTS.md.
  - `[low]` `[reject]` Blind, Intent: krótsze okno po puszczeniu (2 interwały + 150 ms) — wystarcza do odróżnienia serii trwającej od zatrzymanej (około 3 kasowań), a dalszy bieg kończy powrót kursora.
  - `[low]` `[reject]` Blind: DW-339 bez wyjaśnienia 15 wpisów `hold` wobec 14 kasowań — różnica z okna `pointerBefore`, nie zmienia wniosku.
  - `[low]` `[reject]` Blind: DW-280 bez odsyłacza do DW-339 w `resolution` — odsyłacz jest w linii `Update` tego samego wpisu.
  - `[low]` `[reject]` Verification gap: przebieg kroku i werdykt (kod wyjścia z `knownRed`) bez testu — wymaga aplikacji; sprawdza E2E (próba 2).
  - `[low]` `[reject]` Intent: brak przebiegu na żywo dla „bez nowych porażek” — należy do etapu E2E.
  - `[low]` `[reject]` Intent: produkt jako przyczyna oparty na wejściu syntetycznym — DW-339 zapisuje zakres niepewności; kontrola nie zmienia `src/`.
- Intent Alignment Auditor: raport opisowy; czyta diff jako odczyt „podział werdyktu” (kontrola nazywa lukę produktu, reszta 4.7e dalej sądzi), rozbieżność powierzchni (przypadki na czystych funkcjach, krok na żywo bez testu) jest zadaniem E2E.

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
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` (domyślne `-Target web`) dwa razy pod rząd -- oba exit 0 i `VERDICT PASS` (kod 2 tylko z N/A podkroku `reopen-open-back` i zapisanym powodem), bez innych wyłączeń; krok 7: `preview-control` bez problemu (rekord z `hoverSeen` i `previewSeen` true), rekordy `cursor-after-done-sample` i `cursor-after-back-sample` obejmują ≥ 3 s po zamknięciu bez `previewOpen` ani `cardHovered`; rekordy 4.7d, 4.7e, 4.7f bez problemu (4.7e: linia `KNOWN RED (DW-339)` w przebiegu jest oczekiwana, dopóki produkt nie jest poprawiony; rekord `known-red` i `knownRed` w podsumowaniu; po 4.7e pole ma dalej tekst znacznika, bo dopełnienie ma 16 znaków); 4.0 bez problemu pasa. Problem tylko w 1b albo 3 (`keydown`, DW-302) to znany niestały: wyłączony jawnie z werdyktu z nazwą kroku i DW-302, jego rekord `page-keys` (rozbicie, pochodzenie) przepisany do werdyktu, i trzeci przebieg; każdy inny problem to porażka. Podkrok `reopen-open-back` N/A (kod 2) tylko z zapisanym powodem.
- `tools/check-netflix-dpad.ps1` -- exit 0, kroki 1–17, `$ExcludedSteps` pusta; noty `late autofocus` (jeśli są) z zamknięciem przez Back; brak problemu `shellForeground`.
- `tools/check-osk-netflix.ps1 -Target foreground` -- exit 0 albo 2 tylko z F5 N/A jak w 11.7 (`managed=false`); regresja `Enter-Step` i wspólnych funkcji.
- Best-effort: `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight` -- exit 0; brak klienta = N/A z powodem.
- Linia bazowa: `check-netflix-dpad.ps1` z 2026-11-23 (C2, `netflix-dpad-evidence-20261123-191012`), `check-osk-netflix.ps1` z 11.15 (`osk-netflix-evidence-20261126-163444`); krok 7 z 11.16 (DW-276) nie jest już wyłączony.

## Auto Run Result

Status: built, 2026-11-26, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series). Route `full`, review `thorough` (pinned), 4 soczewki (Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment).

Zmiana: oba skrypty kontroli dostają `-SelfTest` (przez `tools/run-check-selftests.ps1`), a decyzje kroków, dla których rejestr miał luki, to czyste funkcje z przypadkami zielonym i czerwonym (`dw238`, `dw271`, `dw272`, `dw275`, `dw276`, `dw280`, `dw291`, `dw293`, `dw298`, `dw302`). Rozstrzygnięcia wpisów są w `## Implementation Notes` i w `deferred-work.md` (DW-225 odrzucony, reszta poprawiona).

Pliki:
- `tools/MediaStation.Checks.psm1` — DW-271 (`Resolve-CursorLanding`), DW-291 (`shellForeground`), DW-293 (`Get-ShellAfterBackBudgetMs`, `Read-ForegroundSettleMs`).
- `tools/check-checks-module.ps1` — lista eksportów modułu.
- `tools/run-check-selftests.ps1` (nowy) — wspólny `-SelfTest`.
- `tools/check-osk-netflix.ps1` — `-SelfTest`, `$stepStarts`, DW-302/298/275/276/280/291/293 (nowe czyste funkcje, podkroki 4.7d–f, próbki po zamknięciu, zatrzask kontroli pozytywnej), opis kroków.
- `tools/check-netflix-dpad.ps1` i `tools/check-netflix-dpad/*` — `-SelfTest`, `Get-PageKeysProblem` (DW-272, DW-302), `Wait-OskSettled` (DW-238), budżet i `shellForeground` w `Close-OskByBack`.
- `tools/check-run-entries.ps1`, `tools/check-dpad-title-steps.ps1` — przypadki `dw*`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` — 11 wpisów (DW-225 `closed`, reszta `done 2026-11-26` z `resolution`).

Przegląd: 29 ustaleń (medium 4, low 20, false 4, maybe-false 1). Poprawki (patch): 2 wpisy medium (korzeń: próbnik po zamknięciu — warunek końca na czasie własnej próbki i dziura między dwoma oknami próbkowania) i 9 low (jeden odczyt faktów w kroku 14, listy faktów bez filtra, runner `-SelfTest` pod 5.1, `try`/`finally` w `Invoke-MouseHold`, dopełnienie przed 4.7f, rejestrator kliknięć w 4.7e, testy `Wait-OskSettled`, przypięcie stałych budżetu, usunięte `Get-OskOpen`, liczniki w problemie). Odroczone: 1 (sonda `elementFromPoint` a hover, medium niezweryfikowane). Odrzucone z powodem: 14 (w wierszach triage).

Zalecenie przeglądu niezależnego: `followup_review_recommended: true` — wyliczone z reguły (dwa poprawione wpisy medium). Niezweryfikowane ryzyko: nowe okablowanie na żywo (ciągłe próbki po zamknięciu w kroku 7, podkroki 4.7d–f, `Wait-OskSettled` w krokach 11 i 13c) nie biegło w dev i zmienia czas i kod wyjścia kontroli; sprawdzi to etap E2E.

Weryfikacja: patrz `## Implementation Notes` (wszystkie komendy z `## Verification` poza listą E2E zielone na UM760).

Pozostałe ryzyka: (1) krok 4.7e zakłada, że `Leave` kończy serię także przy puszczeniu przycisku poza oknem (kontrola od 11.16), a 4.7d zakłada drogę `up x3, left x10, down x3, right x2` do „Gotowe”; czerwień na żywo przy zielonych testach okna to wpis produktu od DW-339, nie zmiana kontroli. (2) Próbkowanie co 100 ms wydłuża krok 7 o około 2 s na rundę.
### Dev próba 2 (po E2E próba 1)

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-26. Etap dev, bez przebiegów na żywo.

Rozstrzygnięcie czterech porażek (szczegóły w `## E2E checks`, „Attempt 1: analiza”): (1) i (2) OSK 4.7e i następstwa: produkt, nowy wpis DW-339; kontrola nazywa lukę (`KNOWN RED (DW-339)`, `-StrictKnownRed`), dopełnia pole do 16 znaków, sprawdza znacznik po serii i kończy serię powrotem kursora; (3) D-pad krok 11, klawisz `AudioVolumeMute` urządzenia: środowisko, kontrola bez zmian; (4) D-pad krok 13 `back-watch`: środowisko (ekran błędu Netflixa po Back, 10 s zamiast 3 s), kontrola bez zmian.

Zmiany: `tools/check-osk-netflix.ps1` (`Get-SeriesExitFindings`, `Add-SeriesExitFindings`, `Add-KnownRed`, `-StrictKnownRed`, dopełnienie, okno po puszczeniu, pętle przywrócenia, zdanie `VERDICT PASS with N KNOWN RED`; `Get-SeriesExitProblems` usunięta), `tools/check-run-entries.ps1` (`dw339-*` 13 przypadków, `dw280-series-*` 8 na `Get-SeriesExitFindings`), `deferred-work.md` (DW-339, dopiski DW-280). Przegląd `thorough` delty (4 soczewki): 9 poprawek (2 medium, 7 low), 7 odrzuconych (Review Triage Log).

Weryfikacja (UM760, 2026-11-26): `check-osk-netflix.ps1 -SelfTest` i `check-netflix-dpad.ps1 -SelfTest` pod 5.1 i pwsh 7, merge checks (`check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step`, `check-checks-module` 5.1 i pwsh, `check-run-entries` 5.1 i pwsh) i `web/` `npm run contracts` + `npm test` (53 plików, 2062 testy): zielone; wyniki: `-SelfTest` OSK 261 przypadków, D-pad 349 przypadków, pod 5.1 i pwsh 7 kod 0; wszystkie merge checks kod 0. Dowód czerwieni: próg „więcej niż 1 kasowanie po wyjściu” w `Get-SeriesExitFindings` podniesiony do 100 daje `check-osk-netflix.ps1 -SelfTest` kod 1 i `FAIL` dla `dw280-series-goes-on-after-the-exit`, `dw339-series-gap-of-attempt-1-is-the-product-gap` i `dw339-routing-a-page-click-is-a-problem-and-the-gap-is-known-red`; zmiana cofnięta. `dotnet test` nie powtórzony: `git diff 8af0c8d -- src/ web/ tools/osk-overlay-probe/` jest pusty, a pełny przebieg z próby 1 (5381 testów, 0 niepowodzeń) dotyczy tego samego `src/`. `followup_review_recommended: true`: dwa poprawione ustalenia medium w tej delcie; niezweryfikowane ryzyko to okablowanie 4.7e na żywo (dopełnienie 16 znaków, okno po puszczeniu, `Add-KnownRed` w werdykcie), które sprawdzi E2E próba 2.

## E2E checks

### Attempt 1

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD: `87cfe039b6db44c15a6ac254f2afa2397e7fe353`. Czas: 2026-11-26, 21:31-22:05 (czas lokalny logów kontroli). Publish Release z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0. Skrót SHA-256 plików `%LOCALAPPDATA%\MediaStation\config\` przed i po każdym przebiegu: bez zmian (oba przebiegi). Po przebiegach nie został żaden proces `MediaStation`. Nie uruchomiono innych `check-browserhost-*`.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| `check-osk-netflix.ps1` (`-Target web`), przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | **fail**, kod 1, `VERDICT FAIL (15 problems)` | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261126-213116` |
| Krok 7 `preview-control` i rekordy `cursor-after-*-sample` (DW-276) | ten sam przebieg | **pass**: krok 7 (`=== 7. ... ===` 21:34:57) bez problemu; wszystkie 15 problemów są w krokach 4, 4b i 4c | j.w. |
| `check-netflix-dpad.ps1`, przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | **fail**, kod 1, `VERDICT FAIL (4 problems)`, kroki 1-13 doszły, 14-17 nie | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261126-220101` |
| `check-osk-netflix.ps1`, przebieg 2 (powtórzenie) | - | **could-not-run**: nie uruchomiono, bo przebieg 1 jest czerwony, a naprawa należy do etapu dev | - |
| `check-osk-netflix.ps1 -Target foreground` i `-ForegroundApp moonlight` | - | **could-not-run**: nie uruchomiono z tego samego powodu (regresja `Enter-Step` do sprawdzenia po poprawce) | - |

#### Porażki

1. **OSK, krok 4, podkrok 4.7e `cursor-series-exit` (nowy, DW-280).**
   - Oczekiwane: po wyjściu kursora z okna co najwyżej jedno usunięcie w ciągu `RepeatIntervalMs`, potem żadnego; po puszczeniu poza oknem żadnego.
   - Zaobserwowane: `series on Usun with the cursor leaving the window: 2 deletions at the exit, 7 after it, 14 after the release`; problemy: `the series went on after the cursor left the window (5 deletions after the exit, at most 1 ...)`, `the series went on after the release outside the window (7, then 14 deletions)`, `the field lost 8 characters but 14 deletions were logged`.
   - Przypuszczenie (guess): seria usuwania w produkcie nie kończy się przy wyjściu kursora albo puszczeniu poza oknem (wpis produktu od DW-339, jak zakłada plan, Design Notes DW-280), albo `Invoke-MouseHold -WhileHeld` w kontroli nie zdejmuje zaczepu i nie wyprowadza kursora tak, jak wzorzec 4.5. Rozstrzygnięcie wymaga logu produktu z tego przebiegu; E2E nie naprawia.
2. **OSK, następstwa 4.7e (to samo źródło, przypuszczenie):** `cursor-hold-short-restore`, `M4: the typed letters changed under the pointer`, `ok-hold-done: the field changed`, `word-123`, `word-digit`, `word-z`, `word-delete`, `word-space`, `word-variant` (`/search?q= does not hold the expected text within 3 s`), `word-long` (`the field changed after the long OK ...`), `hold-pad` (`... does not hold the expected text within 3 s`), `ok-hold-delete` (`the field is not a prefix of what was typed`). Pole zostało z innym tekstem po 4.7e, a kolejne podkroki zakładają tekst z początku. Przed 4.7e (`cursor-hold-delete-restore`, `cursor-series-exit-pad`) pole miało oczekiwaną treść.
3. **D-pad, krok 11 `before-search` i `before-fresh-search`.**
   - Oczekiwane: brak `keydown` na stronie po kroku 7.
   - Zaobserwowane: `the page saw keydown x1 [AudioVolumeMute x1; isTrusted 1; field 0; repeat 0; modifiers none] in step 7 x1 [foreground app netflix-dpad-check; device x1]; keys outside the product's key map come from a device, not the product` (oba kroki).
   - Przypuszczenie: `AudioVolumeMute` pochodzi z urządzenia (klawisz spoza mapy produktu), nie z produktu i nie z kontroli; to nowa diagnoza DW-272 działa, ale przebieg nie rozstrzyga, czy klawisz jest źródłem zewnętrznym (sprzęt/pulpit UM760) czy skutkiem kroku 7. Zapisane jako dane dla builda i recenzji; nie ma tu dowodu na zmianę produktu.
4. **D-pad, krok 13 `back-watch`.**
   - Oczekiwane: po Back na stronie oglądania `pageScreen` inny niż `watch` w 8 s.
   - Zaobserwowane: `back-watch: no pageScreen other than watch within 8 s` (22:04:34), potem `run aborted: Exception calling "GetResult" with "0" argument(s): "Operacja została anulowana."` i kroki 14-17 nie biegły.
   - Przypuszczenie: odrzucona operacja asynchroniczna (CDP) przy zerwanym połączeniu albo przerwanie przebiegu przez środowisko sesji (sesja agenta E2E była w tym czasie wznawiana); nie wiadomo, czy to regresja zmiany. Krok 13 `back-watch` jest w linii bazowej C2 (2026-11-23) zielony.

Nowe pola z 8.19 i `$ExcludedSteps`: nie sprawdzono, bo przebieg D-pad przerwał się w kroku 13. Każdy z 11 wpisów rejestru ma przypadek `-SelfTest` (zielony w buildzie); żywo potwierdzono tylko DW-276 (krok 7 czysty w przebiegu 1). DW-280 na żywo: 4.7e czerwony (punkt 1), 4.7d i 4.7f bez osobnego rekordu problemu (4.7f nie odróżnialny od następstw punktu 2).

E2E verdict: fail

### Attempt 1: analiza (Dev, próba 2)

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), 2026-11-26. Dowody czytane tylko do odczytu: oba katalogi dowodów i `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-26.jsonl`. Żadnej kontroli na żywo nie uruchomiono.

1. **OSK 4.7e `cursor-series-exit`: produkt (DW-339), kontrola tylko nazywa go i chroni pole.** Log: 15 wpisów `oskPointerApplied` `hold` z `deleted` true co ok. 118 ms od 21:32:17.265 do 21:32:18.945. Kursor wyszedł ok. 21:32:17.5, przycisk puszczony poza oknem ok. 21:32:18.07 (czas z kodu kontroli), a seria trwała do 21:32:18.945, kiedy kursor wrócił do okna; dopiero pierwszy `Move` z puszczonym przyciskiem (DW-246, 11.16) skończył `_hold`. Seria wymazała całe pole (8 znaków, 14 wpisów). To nie jest błąd pomiaru: zaczep zdjęty i `SetCursorPos` są wzorcem 4.5, a skutek widać w logu produktu. Okno nie dostało ani `MouseLeave`, ani `Up`, a testy okna podają je ręcznie (DW-336 opisuje to samo wejście bez `MouseLeave`). Poprawki kontroli (każda z przypadkiem `-SelfTest` `dw339-*` w `check-run-entries.ps1`): `Get-SeriesExitFindings` dzieli werdykt na `problems` i `productGap`; luka produktu to `KNOWN RED (DW-339)` (`Add-KnownRed`, `-StrictKnownRed` robi z niej problem); warunek „znak stracony = kasowanie zalogowane” nie jest sądzony, gdy seria opróżniła pole; dopełnienie ma 16 znaków (zamiast 4), po puszczeniu kontrola czeka 2 interwały (nie 0,8 s) i kursor wraca do okna, więc seria nie biegnie dalej; pętle przywrócenia znacznika mają 30 kliknięć (zamiast 8).
2. **OSK następstwa (`cursor-hold-short-restore`, M4, `ok-hold-done`, `word-*`, `hold-pad`, `ok-hold-delete`): to samo źródło.** Seria skasowała znacznik, więc kolejne podkroki liczyły na tekst, którego nie było. Dopełnienie 16 znaków i krótsze okno po puszczeniu zostawiają znacznik; to potwierdzi E2E.
3. **D-pad krok 11 `before-search` i `before-fresh-search`: środowisko.** `AudioVolumeMute` (kod 173) z `isTrusted` w kroku 7, o 22:02:11.771 UTC: 15 ms przed wstrzykniętym przez kontrolę „right” (22:02:11.786) i w środku serii „right” co 0,5 s; log produktu nie ma wpisu audio w tej chwili, kontrola nie wysyła kodu 173, mapa produktu go nie zawiera. To klawisz urządzenia (diagnoza DW-272 zadziałała). Dwa problemy to jedno zdarzenie: rejestrator strony jest jeden na dokument i zostaje bez zerowania między `before-search` a `before-fresh-search`. Linia bazowa C2 (2026-11-23) nie miała takiego klawisza. Kontrola się nie zmienia: klawisz spoza mapy nadal jest problemem (złagodzenie ukryłoby wyciek klawisza przez produkt), a E2E próba 2 pokaże, czy to jednorazowe. Przypadek `dw272-delta-takes-the-last-keys` już pokrywa klawisz urządzenia.
4. **D-pad krok 13 `back-watch` i `run aborted`: środowisko (Netflix), bez zmiany kontroli.** Back obsłużony 22:04:26.331, nowy dokument (`pageHello`) 22:04:28.647, a `pageScreen` dopiero 22:04:38.710 jako `error` (`root` true), 10 s po Back; w linii bazowej `browse` przychodził po 2,8 s. Okno 8 s skończyło się 22:04:34, więc `screens: []`. Następnie sesja CDP padła przy przejściu strony na ekran błędu Netflixa (`Operacja została anulowana`), a przebieg 22:04:44 zakończył aplikację kodem 0. Przyczyna leży po stronie Netflixa i konta (ekran błędu po wyjściu z odtwarzacza), nie zmiany 11.17 (13d nie dotyka kodu zmienionego w tym tickecie: `Wait-OskSettled` i budżet Back są w 11 i 13c, przed 13d). E2E próba 2 powtórzy krok; jeśli ekran `error` wróci w kroku 13d, to wpis o `back-watch` dla Netflixa, nie kontroli.

Zmiany tego wejścia: `tools/check-osk-netflix.ps1`, `tools/check-run-entries.ps1`, `deferred-work.md` (DW-339 nowy, DW-280 dopisek). `tools/check-netflix-dpad*` bez zmian.

### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). HEAD: `19e58697b47f37854fbbdc1f8240fed2cf76c6cf` (dev próba 2: `9b373fb`, `19e5869`). Czas: 2026-11-26, 23:04-23:22 (czas lokalny logów kontroli). Publish Release z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0. Skrót SHA-256 plików `%LOCALAPPDATA%\MediaStation\config\` przed pierwszym i po ostatnim przebiegu: bez zmian (sprawdzony po każdym przebiegu). Po przebiegach nie został żaden proces `MediaStation`. Nie uruchomiono innych `check-browserhost-*`. Procesy `msedge` z 22:51 istniały przed startem i nie były ruszane.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| OSK `-Target web`, przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | **pass**, kod 0, `VERDICT PASS with 2 KNOWN RED` (oba DW-339, krok 4 `cursor-series-exit`; rekord `known-red`) | `osk-netflix-evidence-20261126-230412` |
| OSK `-Target web`, przebieg 2 | to samo | **pass**, kod 0, `VERDICT PASS with 2 KNOWN RED` (te same dwie linie DW-339) | `osk-netflix-evidence-20261126-230902` |
| Krok 7 `preview-control` (DW-276), oba przebiegi | j.w. | **pass**: rekord `preview-control` z `hoverSeen` i `previewSeen` true (hover w 0,83 s, podgląd od 1,86-1,9 s); rekordy `cursor-after-done-sample` i `cursor-after-back-sample` obejmują 3,06-3,10 s (52 próbki w przebiegu 2, co ok. 120 ms), wszystkie z `inView` true, `cardHovered` false, `previewOpen` false | `measurements.jsonl` obu katalogów, `results-preview-control.png` |
| Krok 4.0 pas, 4.7d, 4.7f, `cursor-hold-short-restore`, kroki 1b i 3, `reopen-open-back` | j.w. | **pass**: bez problemu, bez N/A, bez problemu `keydown`; po 4.7e pole ma 4 znaki (`cursor-hold-short-restore: True`), kolejne podkroki zielone (naprawa porażki 2 z próby 1) | log przebiegów, kod 0 (nie 2) |
| OSK 4.7e (DW-280, DW-339) | j.w. | **pass z KNOWN RED**: seria usuwania trwa po wyjściu kursora i po puszczeniu poza oknem (5 usunięć po wyjściu, 7 po puszczeniu, 11 razem); to luka produktu DW-339, nazwana w kontroli, nie zmienia kodu wyjścia; skutek nie psuje już reszty (porażka 2 z próby 1 nie wróciła) | rekordy `known-red` |
| D-pad | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | **pass**, kod 0, kroki 1-17 doszły, `VERDICT PASS`, `$ExcludedSteps` pusta; krok 11: brak `AudioVolumeMute`, `late autofocus False`, brak problemu `shellForeground`; krok 13 `back-watch` przeszedł, kroki 14-17 biegły (`final: keydown 0`) | `netflix-dpad-evidence-20261126-231342` |
| OSK `-Target foreground` | `... tools/check-osk-netflix.ps1 -Target foreground` | **pass**, kod 0, `VERDICT PASS` (Notepad) | `osk-foreground-evidence-20261126-231906` |
| OSK `-Target foreground -ForegroundApp moonlight` | `... -Target foreground -ForegroundApp moonlight` | **pass**, kod 0, `VERDICT PASS` (5 z 5 punktów, klient Moonlight na UM760) | `osk-foreground-evidence-20261126-232056` |

Porażki z próby 1: (1) i (2) OSK 4.7e i następstwa: 4.7e jest teraz `KNOWN RED (DW-339)` bez wpływu na kod wyjścia, następstw nie ma; (3) D-pad krok 11 `AudioVolumeMute`: nie wrócił w tym przebiegu (jednorazowe zdarzenie urządzenia, potwierdza ocenę dev); (4) D-pad krok 13 `back-watch`: nie wrócił, ekran błędu Netflixa się nie pojawił (jednorazowe).

Rozstrzygnięcia rejestru na żywo (jedno zdanie): DW-276 poprawiony i potwierdzony na żywo (krok 7 czysty w dwóch przebiegach, seria po zamknięciu bez hover i podglądu; odroczona obawa, że próbkowanie samo wywoła hover, nie zaszła: w 104 próbkach po zamknięciu `cardHovered` false). DW-280 poprawiony: 4.7d i 4.7f zielone na żywo, 4.7e nazywa lukę produktu DW-339. DW-298: pas 4.0 czysty, `reopen-open-back` bez N/A. DW-302: kroki 1b i 3 bez `keydown` w obu przebiegach (niestałości nie złapano, rozbicie nie było potrzebne). DW-238: D-pad bez `late autofocus` (ścieżka zamknięcia nie została wywołana; pokrywa ją `-SelfTest`). DW-272: D-pad bez problemu `keydown` w krokach 8, 14, 16. DW-291 i DW-293: brak `shellForeground` w Back kroków 11 i 13c przy domyślnym budżecie (jak w linii bazowej). DW-271, DW-275: bez wpływu na żywym przebiegu (czerwone i zielone przypadki w `-SelfTest`). DW-225: odrzucony (bez zmian).

E2E verdict: pass

### Attempt 3

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`, sprawdzone poleceniem z AGENTS.md). HEAD: `099c44a43a0f59ea1f1eb1c4fd14a69fb5cda259` (po przeglądzie niezależnym; zmienił `tools/check-*`). Czas: 2026-11-27, 00:54-01:11 (czas lokalny). Publish Release z HEAD: `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained true`, kod 0. Skrót SHA-256 każdego pliku `%LOCALAPPDATA%\MediaStation\config\` przed pierwszym przebiegiem i po każdym przebiegu: bez zmian (5 przebiegów). Po przebiegach nie został żaden proces `MediaStation`. Procesy `msedge` z 22:51 (26.11) istniały przed startem i nie były ruszane. Nie uruchomiono innych `check-browserhost-*`. Nic w kodzie ani w skryptach nie zmieniono.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| OSK `-Target web`, przebieg 1 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1` | **pass**, kod 0, `VERDICT PASS with 2 KNOWN RED` (oba DW-339, krok 4 `cursor-series-exit`), bez N/A, bez problemu | `osk-netflix-evidence-20261126-235407` |
| OSK `-Target web`, przebieg 2 | to samo | **pass**, kod 0, `VERDICT PASS with 2 KNOWN RED` (te same dwie linie DW-339) | `osk-netflix-evidence-20261126-235911` |
| Krok 7 `preview-control` (DW-276), przebieg 1 | j.w. | **pass**: rekord `preview-control` z `hoverSeen` i `previewSeen` true (1,9 s); `cursor-after-done-sample` 25 próbek do 3005 ms i `cursor-after-back-sample` 26 próbek do 3064 ms: `cardHovered` false, `previewOpen` false, `inView` true we wszystkich | `measurements.jsonl` przebiegu 1, `results-preview-control.png` |
| Krok 4.0 pas, 4.7d, 4.7f, `reopen-open-back`, kroki 1b i 3 | j.w. | **pass**: bez problemu, bez N/A (kod 0, nie 2), rekordów `page-keys` 0; rekordy `cursor-hold-done`, `cursor-hold-short`, `cursor-hold-short-restore-field`, `ok-hold-done` są; `reopen-open-back` drift 0 px | log przebiegów, `measurements.jsonl` |
| OSK 4.7e (DW-280, DW-339) | j.w. | **pass z KNOWN RED** w obu przebiegach: 5 usunięć po wyjściu kursora, 7 po puszczeniu poza oknem, 11 razem; rekordy `known-red` 2, kod wyjścia 0. Reszta 4.7e i kolejne podkroki bez problemu (pole zachowało znacznik) | rekordy `known-red`, `cursor-series-exit*` |
| D-pad | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` | **pass**, kod 0, kroki 1-17 doszły (`=== 1. ... ===` do `final: keydown 0`), `VERDICT PASS`, `$ExcludedSteps` pusta; krok 11: brak `AudioVolumeMute`, `late autofocus False`, brak problemu `shellForeground`; krok 13 `back-watch` przeszedł; rekordów `page-keys` 0 | `netflix-dpad-evidence-20261127-000357` |
| OSK `-Target foreground` | `... tools/check-osk-netflix.ps1 -Target foreground` | **pass**, kod 0, `VERDICT PASS` (Notepad); jedyne N/A to F5 z `managed=false`, jak w 11.7 | `osk-foreground-evidence-20261127-000907` |
| OSK `-Target foreground -ForegroundApp moonlight` (best-effort) | `... -Target foreground -ForegroundApp moonlight` | **pass**, kod 0, `VERDICT PASS` (5 z 5 punktów, klient Moonlight) | `osk-foreground-evidence-20261127-001045` |

Poprawki przeglądu niezależnego (commit `099c44a`) na żywo: filtry `close` (4.6, `cursor-hold-done`, `reopen-open-back`) nie dały problemu ani fałszywego N/A; strażnik wyjścia kursora w 4.7e przepuścił `productGap` do `KNOWN RED` (kursor faktycznie wyszedł); próbki po zamknięciu bez przerwy i bez „not measured”; `fresh-search` D-pad bez fałszywej czerwieni (`late autofocus False`); runner `-SelfTest` nie był częścią przebiegów na żywo (pokrywa go dev i przegląd).

Porażki z prób 1 i 2: (1) OSK 4.7e i następstwa: nazwana luka DW-339, bez następstw, jak w próbie 2; (2) D-pad krok 11 `AudioVolumeMute` i krok 13 `back-watch`: nie wróciły w próbach 2 i 3 (dwa przebiegi pod rząd bez), więc to były zdarzenia jednorazowe.

Rozstrzygnięcia rejestru na żywo (jedno zdanie): DW-276 potwierdzony drugi raz na żywo (krok 7 czysty, seria po zamknięciu bez hover i podglądu, 51 próbek w przebiegu 1; obawa o hover od sondy `elementFromPoint` zdjęta: `cardHovered` false w całej serii). DW-280 poprawiony: 4.7d i 4.7f zielone, 4.7e nazywa lukę DW-339. DW-298 pas 4.0 czysty, `reopen-open-back` bez N/A. DW-302: kroki 1b i 3 bez `keydown` w czterech przebiegach próby 2 i 3 (niestałości nie złapano). DW-238: D-pad bez `late autofocus` (ścieżka zamknięcia pokryta przez `-SelfTest`). DW-272: brak problemu `keydown` w krokach 8, 14, 16. DW-291 i DW-293: brak `shellForeground` w Back kroków 11 i 13c. DW-271, DW-275: bez wpływu na przebiegu (pokryte przez `-SelfTest`). DW-225: odrzucony (bez zmian).

E2E verdict: pass

## Independent review

Sesja „Review 11.17” (bmad-review, pełny przegląd bez wskazanych soczewek), 2026-11-27, ran on UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`). Treść: diff gałęzi `ticket/11.17-przeglad-kontroli-check-osk-netflix-i-check` względem `master` na HEAD `6f4e021` (bez `_bmad-output/`). Klasa: kod. Soczewki: adversarial, edge-case-hunter (z planem i commitami jako `claims`), verification-gap; structure i prose nie dotyczą kodu. `also_consider`: ryzyko z `## Auto Run Result` (okablowanie na żywo bez `-SelfTest`: próbki kroku 7, 4.7d-f, `Wait-OskSettled`, `KNOWN RED`). Sekcji przeglądu planu nie brano za pewnik. Przebiegów na żywo nie było (bez aplikacji, Edge i Netflixa); logów aplikacji z `%LOCALAPPDATA%` nie czytano.

Ustalenia: 33 (adversarial 14, edge-case-hunter 14, verification-gap 5); po złączeniu tych samych twierdzeń 21 grup. Patch 9, defer 4 (DW-340 do DW-343), reject 8.

Triage (grupa: decyzja, powód):
- Filtr `close -eq $true` w 4.6 (`$cornerApplied`), `cursor-hold-done` (`closeRequested`) i `reopen-open-back` (`$reopenApplied`) nigdy nie trafia (adversarial): **patch**. `close` to enum `OskCloseKey?` logowany jako tekst (`JsonStringEnumConverter`, `"done"`, `"back"`), a `'done' -eq $true` daje `False` pod 5.1 i 7 (sprawdzone). Wiersze Review Triage Log z 2026-11-26, które to odrzuciły („`'done' -eq $true` jest prawdą”), są błędne. Teraz `$null -ne $_.data.close`; martwy człon usunięty też z `Get-DoneHoldProblems` (wynik ten sam).
- 4.7e: kontrola nie sprawdza, że kursor naprawdę wyszedł z okna, więc błąd kontroli mógłby trafić do `KNOWN RED (DW-339)` (adversarial, edge-case-hunter): **patch**. Kursor odczytany na końcu czekania poza oknem (`Test-InRect`), `Get-SeriesExitFindings -CursorLeft`: przy kursorze w oknie problem kontroli, `productGap` pusty. Przypadki `review-series-cursor-that-stayed-in-is-a-check-problem`, `review-series-cursor-that-stayed-in-files-no-product-gap`, `review-series-cursor-that-left-keeps-the-product-gap`.
- Próbki po zamknięciu: pierwsza przerwa (od startu stopera do pierwszej próbki) nie była sądzona, więc jedna późna próbka przechodziła (verification-gap, adversarial, edge-case-hunter): **patch**, przypadek `review-after-close-one-late-sample-is-not-measured`.
- Próbka bez faktów (`inView`, `cardHovered`, `previewOpen` nie bool) przechodziła jako cicha (edge-case-hunter, verification-gap, adversarial): **patch**, problem „not measured”, przypadek `review-after-close-a-sample-with-no-facts-is-not-measured`. Wyrażenie strony zawsze zwraca te pola jako bool, więc na żywo nic się nie zmienia.
- Stoper kroku 7 startuje po `Wait-OskClosed`, a komentarze mówiły „od zamknięcia” (wszystkie trzy soczewki): **patch** komentarzy, **defer** pełnej poprawki jako DW-340 (wymaga żywego przebiegu).
- `run-check-selftests.ps1` liczył przypadek `FAIL` przy kodzie 0 jako zielony, a gałąź `-SelfTest` dawała `exit $null` = 0, gdy runner nie dobiegł końca (adversarial, edge-case-hunter): **patch** w runnerze i w obu kontrolach.
- `-StrictKnownRed` bez testu powiązania z parametrem kontroli (verification-gap): **patch**, przypadek `review-strict-known-red-is-the-switch-of-the-check` (AST: przełącznik w `param` i odczyt w `Add-KnownRed`).
- Blok przypadków `Add-KnownRed` w `check-run-entries.ps1` bez `finally` (edge-case-hunter): **patch**, `try`/`finally` z wyzerowaniem kontekstu i usunięciem pliku.
- `fresh-search`: `$lateAutofocus` liczone przed `Wait-OskSettled` (do 6 s), więc autofokus w trakcie czekania dawał fałszywą czerwień (edge-case-hunter): **patch**, ponowny odczyt po czekaniu.
- Budżet po Back to nie twarda granica (`Win32WindowManagerPort.cs`), a miejsca wywołania budżetu nie mają testu (edge-case-hunter, verification-gap): **patch** komentarzy, **defer** jako DW-341.
- `Wait-OskSettled` zamyka każdą otwartą OSK bez sprawdzenia `pageTextFocus {active: true}` (adversarial, edge-case-hunter): **defer** jako DW-342 (severity medium: reguła wymaga dowodu pary w logach zielonych przebiegów i przebiegu D-pad).
- 4.7d bez sprawdzenia dojścia do „Gotowe”; w 4.7e liczba kasowań wobec długości pola nie jest sądzona, gdy seria biegnie (adversarial, edge-case-hunter): **defer** jako DW-343 (obie poprawki wymagają żywego przebiegu; tolerancja ±1 bez danych o opóźnieniu logu dawałaby fałszywą czerwień).
- `Add-KnownRed` bez listy dozwolonych i z kodem 0 (adversarial): **reject**. Jedno miejsce wywołania (`Add-SeriesExitFindings`, tylko DW-339), linia `VERDICT PASS with N KNOWN RED`, rekord `known-red` i `-StrictKnownRed`; to sposób z AGENTS.md („Acceptance and verification”). Seria biegnie już do powrotu kursora, więc „gorzej niż próba 1” nie ma miary.
- `reopen-open-back`: okno poza kursorem daje N/A zamiast problemu (adversarial, edge-case-hunter): **reject**. Decyzja planu (DW-298): po ponownym otwarciu okno idzie za monitorem shella (11.16, komentarz `Get-ReopenClipVerdict`), więc kursor poza nim nie jest błędem zaczepu, a N/A ma powód i kod 2; E2E próba 2 bez N/A w obu przebiegach.
- 4.7f po serii 4.7e i brak sprawdzenia `LongPressMs > RepeatIntervalMs` (adversarial): **reject**. Powrót kursora i ruch z puszczonym przyciskiem kończą serię (DW-246), 4.7f zielony w dwóch przebiegach E2E; progi pochodzą z `input.json` kontroli.
- `Wait-OskSettled`: długi odczyt logu między próbkami (adversarial): **reject**. Licznik `oskOpened` zmienia się trwale, więc otwarcie między próbkami restartuje ciszę; przeoczone byłoby tylko otwarcie i zamknięcie między próbkami, a to nie kradnie klawiszy.
- Krok 14: rozbicie wszystkich klawiszy zamiast obcych (adversarial): **reject**. Problem ma dopisek `for N trustedKeyDispatched`, więc czytelnik oddziela klawisze odtwarzacza; obcych klawiszy nie da się wskazać bez dopasowania do `trustedKeyDispatched`.
- `Read-ForegroundSettleMs`: wartość spoza zakresu daje 300 (adversarial): **reject**. `ConfigValidation.cs:575-580` odrzuca taką wartość (błąd konfiguracji), produkt jej nie przycina, więc nie działa z nią.
- Wyjątek CDP w jednej z ok. 30 próbek przerywa przebieg (adversarial): **reject**. Przerwany przebieg kończy się bez `VERDICT PASS` (kod różny od 0), to nie jest fałszywa zieleń.
- `Get-ReopenClipVerdict` przy zerowym prostokącie okna (edge-case-hunter): **reject**. `GetWindowRect` po `Wait-OskOpen` z oknem widocznym; zerowy prostokąt nie zawiera punktu, więc daje N/A z powodem w rekordzie, a E2E próba 2 nie miała N/A.

Zmiany (commit niżej): `tools/check-osk-netflix.ps1`, `tools/check-netflix-dpad.ps1`, `tools/check-netflix-dpad/steps-11-search.ps1`, `tools/MediaStation.Checks.psm1` (komentarz), `tools/run-check-selftests.ps1`, `tools/check-run-entries.ps1` (6 nowych przypadków), `deferred-work.md` (DW-340 do DW-343). Zmiany w `tools/check-*` działają na żywo (4.7e, krok 7, filtry `close`, `fresh-search`), więc E2E trzeba powtórzyć.

Weryfikacja (UM760, 2026-11-27):
- `check-osk-netflix.ps1 -SelfTest`: 5.1 i pwsh 7, kod 0, 267 przypadków w 2 skryptach (było 261). `check-netflix-dpad.ps1 -SelfTest`: 5.1 i pwsh 7, kod 0, 355 przypadków w 5 skryptach (było 349).
- Merge checks: `check-dpad-verdict`, `check-watch-keys-prompt`, `check-dpad-title-steps`, `check-dpad-login-step` (5.1), `check-checks-module` i `check-run-entries` (5.1 i pwsh 7): kod 0. `web/`: `npm run contracts`, `npm test`: 53 pliki, 2062 testy, kod 0. `dotnet test MediaStation.slnx`: 5380 zakończonych powodzeniem, 0 niepowodzeń, kod 0.
- Parser 5.1 i 7 na zmienionych plikach: 0 błędów; pliki ASCII, CRLF w drzewie jak przed zmianą. `git diff --stat 8af0c8d -- src/ web/ tools/osk-overlay-probe/`: puste.
- Dowód czerwieni: pierwsza przerwa liczona od 0 cofnięta i warunek `-CursorLeft` wyłączony: `check-run-entries.ps1` kod 1, `FAIL` dla `review-after-close-one-late-sample-is-not-measured`, `review-series-cursor-that-stayed-in-is-a-check-problem`, `review-series-cursor-that-stayed-in-files-no-product-gap`; po przywróceniu kod 0. Runner na skrypcie z `PASS a`, `FAIL b` i kodem 0: `SELFTEST FAIL`, kod 1.