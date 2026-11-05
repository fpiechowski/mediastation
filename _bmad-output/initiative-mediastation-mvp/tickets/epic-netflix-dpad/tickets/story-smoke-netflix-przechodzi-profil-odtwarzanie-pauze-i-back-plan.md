---
title: '`--smoke netflix` przechodzi profil, odtwarzanie, pauzę i Back'
type: 'feature'
ticket: '23'
created: '2026-11-05'
status: done
baseline_revision: '89329eb85d87a1be43ffd0b12553c6f7b1447b50'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: ['{project-root}/AGENTS.md']
warnings: ['oversized']
deferred:
  - summary: >-
      Bramka quality w --smoke patrzy tylko na videoHeight >= 1080, więc tytuł panoramiczny przycięty do ok. 1920x800 mógłby dać resolutionTooLow.
    evidence: |-
      Niesprawdzone. Rozstrzyga pomiar videoWidth/videoHeight tytułu 2.39:1 na Netflixie w Edge na UM760 (czy Netflix koduje pasy w obrazie, czy tnie kadr). PageMedia nie ma width.
    location: >-
      src/MediaStation.Core/Smoke/SmokeFlow.cs (CheckWatching, MinHeight)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Po wpisie 22 `--smoke netflix` kończy się na `hello`, a R11/AD-13 wymagają profilu syntetycznym OK, odtwarzania ≥ 1080p bez błędu DRM, pauzy, reguły Back i key systemu w logu przy każdym przebiegu. Próba 3 (`refs/epic7-attempts/7.23-attempt3`) zbudowała to, ale przy pominiętej bramce profilu restartuje przeglądarkę, a na żywo (UM760, 17 startów) żaden wariant restartu bramki nie przywraca.

**Approach:** Patch próby 3 jest bazą. Cała maszyneria restartu bramki znika; przebieg bez bramki przechodzi bez kroku `profile`, a `smokeReport` ma pole `profileGate` (`shown`/`skipped`) zamiast `profileGateRestarted` (decyzja użytkownika 2026-11-05). Do tego poprawiony tekst AD-13, testy i `check-smoke.ps1`.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), sprawdzone 2026-11-05 komendą z AGENTS.md; zapisuj ją w Implementation Notes.
- Bez tytułu i id w repo: profil to ten z ringiem drivera, tytuł to pierwsza karta z ringiem na `/browse`.
- Jedna przeglądarka na przebieg: jeden `StartApp`, jeden `StopApp` (`cmdId` 2), jedno `ActivateWindow` na `AppWindowAttached`.
- `profileGate`: `shown`, gdy przebieg wysłał OK na `profiles`; inaczej `skipped`, gdy nawigacja wysłała OK na `browse`/`modal`/`title` bez wcześniejszego OK na `profiles` albo doszła do `watch` bez kroku `profile`; inaczej `null` (przebieg skończył się przed tą chwilą). `shown` wygrywa z wcześniejszym `skipped`.
- Krok `profile` (wyjście z bramki po OK, jak w próbie 3) jest wymagany tylko przy bramce: zaliczony przebieg z `shown` zawsze go ma, a z `skipped` zalicza bez niego (kod 0).
- Key system logowany przy każdym przebiegu, także przy `media` z `height: 0` (bez klatki) i po porażce (`FillKeySystem`), jak w próbie 3.
- Czas tylko przez wstrzyknięty `TimeProvider`; automat dostaje `now` (AD-3, AD-14). Lista metod CDP AD-1 bez zmian, bez `Runtime.enable`; `media` to rekord Core ze schematem i typem TS (AD-16).
- Żywa kontrola czeka na `foreground.lock` pomiaru (AGENTS.md); `limit` albo brak sesji daje „nie dotyczy” z powodem.

**Never:**
- Bez restartu przeglądarki, fazy `Restarting`, `restartFailed`, `profileGateRestarted`, `_restartAfterClose`, `CloseForRestart`, `prepareClose` na `/browse` po Back i bez porażki `profileGateMissing` (ani kodu 8 z powodu braku bramki). Bez kolejnych hipotez o przywracaniu bramki i bez czekania na czas.
- Bez osobnych kodów wyjścia (epic-deploy-resilience); bez Orchestratora, shella, WebView2, InputHub i AudioRoutera w trybie Smoke; Orchestrator nie zmienia stanu od `PageScreenReported`/`PageMediaReported`.
- Bez `currentTime`, `seek`, `video.pause()` z kodu smoke; pauza tylko `action{ok}`. Bez ukrywania łatki EME, bez nowych globali na `window`.
- Bez zmian w plikach ticketów, retro i `tickets.toml`; patch nie trafia do repo jako plik.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Z bramką | `profiles` → OK → `browse` → OK, OK → `modal` → OK → `watch`, `playing`, `media` ≥ 1080 z `keySystem`, OK → `paused`, Back `true`, `true`, `false` | stop od razu; `steps: [window, hello, profile, play, quality, pause, back, stop]`, `profileGate: shown`; kod 0 | brak |
| Bez bramki | jak wyżej, ale od `browse` (tik OK na `browse` bez OK na `profiles`) | OK jak zwykle, gra, pauza, Back; po Back `false` od razu `StopApp` (bez `prepareClose`, bez drugiego `StartApp`); `steps: [window, hello, play, quality, pause, back, stop]`, `profileGate: skipped`; kod 0 | brak |
| `watch` bez bramki | pierwszy ekran nawigacji `watch` bez OK na `profiles` | `BeginWatching`, `profileGate: skipped`, przebieg jak wyżej | brak |
| Bramka później | tik OK na `browse` (skipped), potem `profiles` → OK → `browse` | krok `profile`, `profileGate: shown`; kod 0 przy pełnym przebiegu | brak |
| Przejściowe `browse` | `browse`, w < 3 s `profiles` → OK | brak OK na `browse`, krok `profile`, `profileGate: shown` | brak |
| Wyjście z bramki bez OK | `profiles` → `browse` w < 3 s, bez OK na `profiles`, potem tik OK na `browse` | bez kroku `profile`, `profileGate: skipped`, przebieg gra dalej i zalicza | brak |
| Porażka bez bramki | np. `resolutionTooLow`, `pauseTimeout`, `backRuleViolated`, `navigationStuck` | zwykły powód, `prepareClose` tylko na adresie `/watch`, stop; `profileGate: skipped`; kod 8 | pierwszy powód wygrywa |
| Przed nawigacją | `helloTimeout`, porażka startu, `webdriverDetected` | zwykły powód, `profileGate: null` | jak w próbie 3 |
| Brak sesji | po `hello` tylko `error` (logowanie) | `errorScreen`, `profileGate: null`; `check-smoke.ps1`: nie dotyczy | jak w próbie 3 |
| `media` bez klatki | `media {height: 0, keySystem}` i `playback{error}` | `playbackError`, `keySystem` w raporcie | jak w próbie 3 |

Pozostałe wiersze próby 3 (limit, utknięcie, jakość, key system, zły `media`, Back) i wpisu 7.22 zostają w mocy bez zmian.

</intent-contract>

## Code Map

- `refs/epic7-attempts/7.23-attempt3`, plik `_bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-smoke-netflix-przechodzi-profil-odtwarzanie-pauze-i-back-attempt3.patch` -- baza: `git show <ref>:<plik> > <scratchpad>/a3.patch`, potem `git apply` z katalogu głównego worktree (sprawdzone 2026-11-05: `git apply --check` czysto na `89329eb`, 27 plików). Do repo nie trafia. Kod próby 3 nie przeszedł przeglądu: oceń go względem tego planu.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` (po patchu, 827 l.) -- do usunięcia: `SmokeReport.ProfileGateRestarted` (l. 22, 33, 49) → `string? ProfileGate` z kluczem logu `profileGate`; pola `_gateRestarted`, `_restartAfterClose`, `_restartStopCmdId` (l. 168-170); `Phase.Restarting` (l. 209) i jej gałęzie w `Handle` (l. 267) i `Wake` (l. 310); sekcja `Restarting` (l. 520-578: `CloseForRestart`, `BeginRestart`, `HandleRestarting`, `StartAgain`, `RestartFailed`); gałąź `_gateRestarted` w `OnNavigationScreen` (l. 454-458, 467) i `WakeNavigating` (l. 488-493); `OnBackAnswered` l. 671 → zawsze `BeginStop`; `Fail` l. 722; `EndClosing` l. 761 → `BeginStop`. `_startCmdId`/`_activateCmdId` mogą wrócić do stałych. Komentarze klasy (l. 59-89, zwłaszcza 69-77, 82-84) i `Steps` (l. 12-15) opisują restart -- przepisać na zasadę `profileGate`. Nowe: śledzenie `profiles` w `OnScreen` i `skipped` w `WakeNavigating`/`OnNavigationScreen` (Design Notes).
- `src/MediaStation.App/Smoke/SmokeRunner.cs:15-16` -- zdanie o restarcie w komentarzu klasy do usunięcia. `SmokeMode.cs`, `SmokeWindowManager.cs` z patcha bez zmian, chyba że zapis raportu czyta `ProfileGateRestarted`.
- `tests/MediaStation.Core.Tests/SmokeFlowTests.Restart.cs` (po patchu, 493 l.) -- zastąpić plikiem `SmokeFlowTests.ProfileGate.cs`: testy pierwszego przebiegu (l. 93-268) przerobić na „bez restartu, `profileGate`”, testy po restarcie (l. 304-493) usunąć. Helpery `Run`, `AssertSent`, `FailedAndStopped`, `FailedAndClosed`, `Crashes`, `Ok(id)`, `Media`, `Playback`, `Screen` są w `SmokeFlowTests.cs`.
- `tests/MediaStation.Core.Tests/SmokeFlowTests.cs:249-250,806` -- asercje `profileGateRestarted` → `profileGate`. `SmokeFlowTests.Phases.cs:58` (`Screen_that_stays_after_three_oks_is_stuck`) -- sprawdź komentarz o braku bramki.
- `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs:160-230` -- test restartu na `Harness` z `FreshTransports` zastąpić testem: prawdziwy host, przebieg bez bramki (`browse` → OK… → `watch` → pauza → Back) na jednym procesie, kod 0, `profileGate: skipped`, jeden start, `Evaluates` bez `prepareClose`, brak żywych procesów, brak `warn`/`error`. Wzór przebiegu z bramką: test z l. ~95. `FreshTransports` (`BrowserHostTests.cs:139`) używają inne testy -- zostaje.
- `tools/check-smoke.ps1` (po patchu) -- nagłówek l. 14-51 (opis restartu, `RunSeconds` 540 i budżet), `$liveRestarts` (l. 89, 450, 582-603), `Test-LiveRun` (l. 334-455): `$restarted`, `$before`, `$after` z restartem, `$expectedLaunches`, kontrola `watch` po drugim starcie, `$expectedSteps`, `profileGateRestarted` w `$detail` i raporcie, `naReason` dla `errorScreen` (l. 352). `Find-FirstWatch` komentarz (l. 302).
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (po patchu) -- AD-13 Smoke: zdanie o kolejności kroków po restarcie, punkt „krok `profile` …” (ustalenie z 13 startów jako fakt i cały restart), punkt `prepareClose` („Tak samo zaczyna się każdy restart bramki…”), punkt `smokeReport` (`profileGateRestarted`, 540 s, ok. 454 s, opis kontroli restartu). AD-7 `media` bez zmian.
- `web/page/runtime/*`, `src/MediaStation.Core/Contracts/*`, `BrowserHost.PageMessages.cs` -- z patcha bez zmian.

## Tasks & Acceptance

**Execution:**
- [x] `src/`, `tests/`, `tools/`, `web/page/runtime/`, `architecture-mediastation.md` -- `git apply` patcha próby 3, potem `npm ci` i `npm run contracts` w `web/` -- baza.
- [x] `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- usunąć maszynerię restartu (Code Map), dodać `ProfileGate` wg Design Notes, przepisać komentarze klasy i `Steps` -- decyzja użytkownika 2026-11-05.
- [x] `src/MediaStation.App/Smoke/SmokeRunner.cs` -- komentarz bez restartu.
- [x] `tests/MediaStation.Core.Tests/SmokeFlowTests.ProfileGate.cs` (zamiast `SmokeFlowTests.Restart.cs`), `SmokeFlowTests.cs`, `SmokeFlowTests.Phases.cs` -- każdy wiersz macierzy z asercją `ProfileGate` i `ToLogData()["profileGate"]`; przy `skipped` po Back `false` dokładnie jeden `StopApp(2)` bez `SendPagePrepareClose` i bez drugiego `StartApp`; brak `profileGateMissing`; plik ≤ 1000 linii.
- [x] `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs` -- test hosta bez bramki zamiast testu restartu (Code Map); przebieg z bramką sprawdza `profileGate: shown`.
- [x] `tools/check-smoke.ps1` -- wg Design Notes: kolejność zależna od `profileGate`, zawsze jeden `appLaunch`, `steps` wg macierzy, `profileGate` w `$detail` i `steps.jsonl`, uwaga w werdykcie dla przebiegów bez bramki, `RunSeconds` 360, nagłówek.
- [x] `architecture-mediastation.md` -- AD-13: zastąpić restart i ustalenie z 13 startów ustaleniem z 17 startów i decyzją (Design Notes), kroki z `profile` tylko przy bramce, pole `profileGate`, budżet 360 s (ok. 289 s ścieżki).

**Acceptance Criteria:**
- Given zalogowany profil Netflixa na UM760, zatrzymana instancja główna i wolna blokada pomiaru, when autor uruchamia `tools/check-smoke.ps1 -Publish` z dwoma przebiegami `--smoke netflix` z rzędu, then oba kończą się kodem 0 po `smokeReport {passed:true}` z niepustym `keySystem`, `maxHeight ≥ 1080` i `profileGate` `shown` (z krokiem `profile`) albo `skipped` (bez niego, z uwagą w werdykcie, że krok `profile` sprawdza odbiór epiki), a każdy przebieg ma jeden `appLaunch`.
- Given ta sama strona w trybie głównym, when gra odcinek, then log ma `pageMedia` z wysokością i key systemem, a stan kafelka i komendy Orchestratora są takie jak bez tego komunikatu.
- Given przebieg smoke kończący się na adresie `/watch` (porażka), when przeglądarka jest zamykana, then dostaje `prepareClose` przed stopem, a raport porażki nazywa powód, ostatni ekran i `profileGate`.

## Implementation Notes

- **Maszyna:** ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), komenda z AGENTS.md 2026-11-05; ten sam wpis `machine` w `steps.jsonl` kontroli.
- **Baza:** patch próby 3 (`refs/epic7-attempts/7.23-attempt3`) nałożony `git apply` na `89329eb` (czysto); `npm ci` i `npm run contracts` nie zmieniły plików wygenerowanych. Patch nie trafia do repo.
- **`SmokeFlow`:** usunięte `Phase.Restarting`, `_gateRestarted`, `_restartAfterClose`, `_restartStopCmdId`, `CloseForRestart`, `BeginRestart`, `HandleRestarting`, `StartAgain`, `RestartFailed`, `EndClosing` i oba `profileGateMissing`; `cmdId` startu i aktywacji znów stałe (1, 3). Back `handled:false` daje stop, a na adresie `/watch` (np. `error` po `watch`) najpierw `prepareClose` (poprawka po przeglądzie); `prepareClose` tylko na `/watch`. Nowa flaga `_gateSkipped`: tik OK, gdy `!_okOnProfiles` po OK (OK na `profiles` ustawia najpierw `_okOnProfiles`), oraz `watch` bez kroku `profile`. Raport: `string? ProfileGate` (`shown` > `skipped` > `null`), klucz logu `profileGate`. Komentarze klasy, `Steps` i `SmokeRunner` bez restartu.
- **Testy:** `SmokeFlowTests.Restart.cs` zastąpiony przez `SmokeFlowTests.ProfileGate.cs` (417 l.): każdy wiersz macierzy z `ProfileGate` i `ToLogData()["profileGate"]`; przebiegi zaliczone sprawdzają dokładnie jeden `StartApp`, jeden `StopApp(2)`, jedno `ActivateWindow`, brak `SendPagePrepareClose` i nic po raporcie (10 min). `SmokeFlowTests.cs`: `profileGate` `shown`/`null` w raporcie i linii logu. `BrowserHostTests.Smoke.cs`: test restartu zastąpiony przebiegiem bez bramki na prawdziwym hoście (jeden proces, kod 0, `skipped`, `Evaluates` tylko `action`×4 i `back`×2, brak żywych procesów, brak `warn`/`error`); przebieg z bramką sprawdza `shown`.
- **`check-smoke.ps1`:** sekwencja wg `profileGate`, zawsze jeden `appLaunch` z zakończonym `ActivateWindow` (poza sekwencją, bo idzie równolegle z `hello`; poprawka po przeglądzie), przy `skipped` sekwencja bez `pageScreen profiles` (bez zakazu w całym logu, bo wiersz „Wyjście z bramki bez OK” ma zaliczać), `profileGate` w `$detail` i `steps.jsonl`, `naReason` „brak sesji” przy `errorScreen` i `profileGate: null`, wpis `profile gate` z listami `shown`/`skipped`, REMARK, gdy żaden przebieg nie miał bramki, werdykt PASS nazywa przebiegi bez bramki, `RunSeconds` 360, nagłówek bez restartu. Skrypt ASCII, parsuje się w Windows PowerShell i pwsh.
- **AD-13:** ustalenie z 17 startów i decyzja użytkownika (tekst z Design Notes), `profile` tylko przy bramce, jedna przeglądarka, `profileGate`, `prepareClose` tylko na `/watch`, budżet 360 s (ok. 289 s), opis kontroli bez restartu.
- **Weryfikacja na UM760 (2026-11-05):**
  - `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
  - `dotnet test MediaStation.slnx -c Release`: 2686 z 2686 zaliczonych.
  - `web`: `npm ci`, `npm run contracts`, `npm run typecheck` (kod 0), `npm test` (39 plików, 1536 testów, kod 0); `git status` bez zmian plików wygenerowanych.
  - `grep` z planu: brak trafień w źródłach (trafiają tylko stare binarki `bin/obj/Debug`, ignorowane przez git).
  - `tools/check-smoke.ps1 -Publish` (Windows PowerShell, `PSModulePath` maszyny, `foreground.lock` nieobecny, zadanie `MediaStation-PauseMeasure` w stanie `Ready`): **kod 0, VERDICT PASS**, dowody `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261105-185028`. Kroki 1-3 `pass`.
    - live run 1: start 18:50:45 UTC, kod 0, 23 s, `profileGate: shown`, `steps: window,hello,profile,play,quality,pause,back,stop`, `keySystem: com.microsoft.playready.recommendation.3000`, `maxHeight: 1080`, jeden `appLaunch`, `watching-1.png` (zrzut przy `pageScreen watch`: czarny ekran z kółkiem ładowania, przed pierwszą klatką).
    - live run 2: start 18:51:08 UTC, kod 0, 18,6 s, `profileGate: skipped` (Netflix pominął bramkę, pierwszy ekran `browse`), `steps: window,hello,play,quality,pause,back,stop`, ten sam `keySystem`, `maxHeight: 1080`, jeden `appLaunch`, brak `pageScreen profiles`, brak `prepareClose`, `watching-2.png` (klatka odcinka).
    - Wpis `profile gate`: `shown: [live run 1]`, `skipped: [live run 2]`, bez uwagi, bo przebieg 1 sprawdził krok `profile` na żywo.
  - **Pozycja pierwszej karty (konto prawdziwe):** przebieg 1 grał od 0,82 s do pauzy na 1,36 s; przebieg 2 zaczął na 87,89 s (punkt wznowienia wybrał Netflix, nie koniec przebiegu 1) i zatrzymał się na 93,97 s. Pozycja na koncie przesunęła się więc tym razem do ok. 94 s, a nie o ok. 1 s na przebieg.
  - Obserwacja: w przebiegu 2 po `paused` przyszło jeszcze `playing` z tą samą pozycją (93,969), a po pierwszym Back znów `paused`; automat był już w `Backing` i fakt nic nie zmienił.
- Krok `profile` przy `profileGate: skipped` nie jest sprawdzany w tym przebiegu; sprawdzają go przebiegi z bramką i odbiór epiki na UM760.

## Plan Change Log

## Review Triage Log

### 2026-11-05 — Review pass
- verdicts: 22 findings — high 0, medium 1, low 17, false 3, maybe-false 1
- findings:
  - `[low]` `[reject]` (blind) Łatka EME i fakt `media` działają w każdej sesji produktu, nie tylko w `--smoke` — świadoma decyzja AD-7 („Ryzyko wykrycia”, wyłącznik bez zmiany protokołu); poprawka wymaga nowej flagi w `PageConfig`, a Netflix gra z łatką bez błędu.
  - `[maybe-false]` `[defer]` (blind) Bramka `quality` patrzy tylko na `videoHeight ≥ 1080`, więc film 2.39:1 przycięty do ok. 1920×800 dałby `resolutionTooLow` — rozstrzyga pomiar `videoWidth`/`videoHeight` tytułu panoramicznego w Edge na UM760; jeśli prawda, medium (fałszywa porażka zależna od pierwszej karty).
  - `[low]` `[reject]` (blind) `errorScreen` z `profileGate: null` w `check-smoke.ps1` to „nie dotyczy”, więc regresja rozpoznania ekranów też — kod 2 nie jest PASS, powód jest nazwany, a rozpoznanie ekranów ma własną kontrolę (`check-netflix-screens.ps1`); pozytywny znak wylogowania to nowa logika.
  - `[low]` `[reject]` (blind) Nic nie sprawdza, że przebieg kończy się na `browse` (Back `false` na `error` też zalicza) — reguła Back (`handled == !root`) jest spełniona, przypadek rzadki, a poprawka to nowa bramka w automacie albo skrypcie.
  - `[low]` `[reject]` (blind) Porażka `ActivateWindow` nie ma własnego powodu, a `ForegroundChanged` jest ignorowane — przebieg i tak kończy się porażką (`navigationTimeout`/`playbackTimeout`, bez fałszywego PASS), a `check-smoke.ps1` wymaga zakończonego `ActivateWindow`; nowy powód to nowa powierzchnia.
  - `[low]` `[reject]` (blind) Termin runnera może wyprzedzić fakt już w kanale (`ReadAsync` z anulowanym tokenem) — okno wyścigu to chwila jednoczesnego zapisu i anulowania (`SmokeRunner.cs:59-66`), czekający `ReadAsync` dostaje fakt od razu; poprawka to nowa gałąź.
  - `[low]` `[reject]` (blind) Budżet 360 s zakłada stop 45 s, a `stoppingTimeout` może mieć do 600 s — 45 to domyślna wartość `Settings` używana na UM760, budżet dotyczy tylko najdłuższej ścieżki porażki, a `-RunSeconds` jest parametrem.
  - `[low]` `[patch]` (blind) `$before` w `check-smoke.ps1` wymagał zakończonego `ActivateWindow` przed `pageHello`, choć aktywacja idzie równolegle — `ActivateWindow` wyjęte z sekwencji, a kontrola po `appLaunch` wymaga `result: completed`.
  - `[low]` `[reject]` (blind) Raport nie niesie wysokości, z której wyszło `resolutionTooLow` (`maxHeight` to maksimum) — tylko diagnostyka, nowe pole raportu to nowa powierzchnia.
  - `[low]` `[reject]` (blind) Zrzut przy pierwszym `watch` pokazuje ładowanie, a nie odtwarzanie, i może pokazać tytuł — zrzut przy `watch` to świadomy wybór z próby 3 (po `playing` pauza i Back przychodzą w ok. 1 s), opisany w nagłówku; zrzuty zostają lokalnie w `%LOCALAPPDATA%`, poza repo.
  - `[low]` `[reject]` (blind) Ponowne OK pauzy może wznowić wideo, gdy pierwsze `paused` spóźni się o > 3 s — strona wysyła `playback` przy zmianie stanu, spóźnienie 3 s jest mało prawdopodobne, a poprawka to śledzenie prób.
  - `[low]` `[patch]` (blind) Linia pomiaru w AD-13 cytowała przebiegi próby 2 bez `profileGate` — zastąpiona przebiegiem tego builda (UM760, 2026-11-05, Edge 156.0.4314.58, `smoke-evidence-20261105-185028`, `shown` 23 s i `skipped` 18,6 s, punkt wznowienia Netflixa).
  - `[false]` `[reject]` (blind) `SmokeRunner.Execute` po cichu pomija nieznane komendy — `SmokeFlow` emituje dziś tylko `StartApp`, `StopApp`, `ActivateWindow`, `SendPageAction`, `SendPageBack` i `SendPagePrepareClose`, które runner wykonuje; nie ma ścieżki do opisanego skutku.
  - `[false]` `[reject]` (blind) Krok `profile` liczy się przed porażką `unexpectedScreen` na `search` — krok to wyjście z bramki po OK, które się stało, a przebieg i tak kończy się porażką z właściwym powodem.
  - `[low]` `[reject]` (edge) `CommandFailed` dla `ActivateWindow` bez własnego powodu — ta sama przyczyna i ocena co wiersz o `ActivateWindow` wyżej.
  - `[medium]` `[patch]` (edge) Back `handled:false` na `error` pokazanym po `watch` (`_onWatch`) dawał stop bez `prepareClose`, więc ekran planu zostawał zajęty (S2) — `OnBackAnswered` zwraca `_onWatch ? BeginClosing : BeginStop`, test w `SmokeFlowTests.Phases.cs`, zdanie w AD-13.
  - `[low]` `[reject]` (edge) Spóźnione `paused` po ponownym OK zalicza pauzę przy grającym wideo — ta sama przyczyna i ocena co wiersz o ponownym OK pauzy wyżej.
  - `[low]` `[patch]` (edge) Nagłówek skryptu i AD-13 mówiły „`pageScreen profiles` przed pierwszym `pageActionDelivered`”, a sekwencja (i automat przy bramce po OK na `browse`) tego nie wymaga — tekst poprawiony na „`pageScreen profiles`, po nim `pageActionDelivered`”.
  - `[low]` `[patch]` (intent) Automat zalicza wiersz „Wyjście z bramki bez OK” jako `skipped`, a skrypt dokładał problem przy każdym `pageScreen profiles` w przebiegu `skipped` — dodatkowa kontrola usunięta, z nagłówka i AD-13 też.
  - `[low]` `[patch]` (intent) Komentarz klasy `SmokeFlow` i nagłówek skryptu mówiły „nic po stronie przeglądarki jej nie przywraca”, mocniej niż ustalenie ticketu — przeredagowane na ustalenie z 17 startów (trzy warianty, bramka wraca nieprzewidywalnie po stronie Netflixa).
  - `[false]` `[reject]` (intent) Notatka „krok `profile` sprawdza odbiór epiki” nie jest w `smokeReport` — `smokeReport` niesie `profileGate: skipped`, a notatka jest w werdykcie skryptu, AD-13, planie i Auto Run Result, czyli w raporcie przebiegu i planie, jak chce ticket.
  - `[low]` `[patch]` (intent) Czasy w AD-13 (26 s, 23,9 s) i w planie (23 s, 18,6 s) z różnych przebiegów — ta sama przyczyna co linia pomiaru AD-13 wyżej; poprawione tą samą zmianą.

## Design Notes

**`profileGate`.** Istniejące `_okOnProfiles` i nowa flaga `_gateSkipped` (w `WakeNavigating` przy wysyłanym OK na ekranie innym niż `profiles`, gdy `!_okOnProfiles`; w `OnNavigationScreen` przy `watch` bez kroku `profile`). Raport: `_okOnProfiles ? "shown" : _gateSkipped ? "skipped" : null`. Flagi nie zmieniają przebiegu: nawigacja, gra i koniec są takie same z bramką i bez niej. Tik po 3 s ustania ekranu zostaje, więc przejściowe `browse` przed bramką nie daje OK.

**Koniec.** Back `handled:false` daje zawsze `BeginStop`. `prepareClose` zostaje tylko na adresie `/watch` (`Fail` z `_onWatch`), jak w próbie 3 przed restartem.

**AD-13, tekst ustalenia.** „Netflix czasem pomija bramkę po starcie, który wybrał profil (profil zapamiętany). Żywe przebiegi (UM760, 2026-11-05, 17 startów): bramka wraca nieprzewidywalnie po stronie Netflixa; ani sam restart, ani sesja doprowadzona do `/watch` i `prepareClose`, ani 35 min przerwy jej nie przywróciły, a w jednej serii wracała po sesji zamkniętej na `/watch` 2-7 min później. Decyzja użytkownika (2026-11-05): przebieg bez bramki zalicza bez kroku `profile` z `profileGate: skipped`; krok `profile` sprawdzają przebiegi z bramką i odbiór epiki na UM760.”

**`check-smoke.ps1`.** `shown`: dotychczasowa sekwencja z `pageScreen profiles` przed pierwszym `pageActionDelivered` i `steps` z `profile`. `skipped`: sekwencja bez `pageScreen profiles`, `steps` `window,hello,play,quality,pause,back,stop`, brak `pageScreen profiles` w logu przebiegu. Inna wartość albo brak pola przy `passed:true` to problem. `naReason` „brak sesji”: `errorScreen` przy `profileGate` `null`. Na końcu jeden wpis `steps.jsonl` `step: 'profile gate'` z listą przebiegów `shown`/`skipped`; gdy żaden nie miał bramki, uwaga (REMARK, nie porażka): „krok `profile` nie był sprawdzony na żywo: Netflix pominął bramkę; sprawdza go odbiór epiki na UM760”. Werdykt PASS nazywa przebiegi bez bramki.

**Budżet.** 60 + 60 + 90 + 9 + 22 + 3 + 45 ≈ 289 s, stąd `RunSeconds` 360.

## Verification

**Commands:**
- `dotnet build MediaStation.slnx -c Release` -- expected: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release` -- expected: wszystkie testy przechodzą.
- `cd web; npm ci; npm run contracts; npm run typecheck; npm test` -- expected: kod 0, `git status` bez zmian wygenerowanych plików poza patchem.
- `grep -rn "profileGateRestarted\|ProfileGateRestarted\|restartFailed\|profileGateMissing\|_restartAfterClose\|Phase.Restarting" src tests tools web/page _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- expected: brak trafień.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` (z `PSModulePath` maszyny: `[Environment]::GetEnvironmentVariable('PSModulePath','Machine')`; przed startem `foreground.lock` nieobecny albo z martwym `pid`) -- expected: kod 0 wg AC1; kod 2 z powodem (limit, brak sesji, blokada) to „nie dotyczy”.

**Manual checks (if no CLI):**
- W `## Implementation Notes`: maszyna, kody, ścieżka `smoke-evidence-*`, `keySystem`, `maxHeight`, `profileGate` każdego przebiegu, czasy UTC startów, zrzut `watching-<n>.png`, przesunięcie pozycji pierwszej karty (konto prawdziwe), oraz zdanie, że krok `profile` przy `skipped` sprawdza odbiór epiki na UM760.

## Auto Run Result

**Status:** built

**Zmiana.** `--smoke netflix` przechodzi start, `hello`, bramkę profilu syntetycznym OK (gdy Netflix ją pokaże), odtwarzanie pierwszej karty z `/browse` ≥ 1080p z key systemem z nowego komunikatu strony `media` (AD-7), pauzę OK-iem i regułę Back do `handled:false`. Baza to patch próby 3. Cała maszyneria restartu bramki (faza `Restarting`, `restartFailed`, `profileGateRestarted`, `_restartAfterClose`, wyzwalacz po `prepareClose`, `profileGateMissing`) jest usunięta i zastąpiona polem `profileGate` (`shown`/`skipped`/`null`) wg decyzji użytkownika z 2026-11-05. Przebieg bez bramki zalicza bez kroku `profile`; krok `profile` sprawdzają przebiegi z bramką i odbiór epiki na UM760.

**Pliki.**
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- automat przebiegu: nawigacja OK-iem, `watch`, `quality`, pauza, Back, `prepareClose` na `/watch`, `profileGate`, bez restartu.
- `src/MediaStation.Core/Contracts/{PageMessages,Messages,MessageTypes,ContractJson}.cs` -- rekord `PageMedia`, Eventy `PageScreenReported`/`PageMediaReported`, schemat (AD-16).
- `src/MediaStation.App/Hosts/Browser/BrowserHost{,.PageMessages}.cs` -- log `pageMedia`, Eventy dla trybu smoke.
- `src/MediaStation.App/Smoke/{SmokeMode,SmokeRunner,SmokeWindowManager}.cs`, `CompositionRoot.cs` -- runner z `TimeProvider`, `ActivateWindow` przez prawdziwy WindowManager.
- `web/page/runtime/{media,runtime,playback}.ts` (+ `media.test.ts`, `bundle.dom.test.ts`) -- łatka EME i obserwator `media`, także `height: 0` ze znanym key systemem.
- `tests/MediaStation.Core.Tests/SmokeFlowTests{,.Phases,.ProfileGate}.cs`, `SmokeModeTests.cs`, `BrowserHostTests.{Smoke,PageMessages,Support}.cs`, `CoreMessageContractTests.cs`, `OrchestratorPlaybackTests.cs` -- przepływ, komunikat i Orchestrator bez zmiany stanu, na fake'ach.
- `tools/check-smoke.ps1` -- żywa kontrola wg `profileGate`, jeden `appLaunch`, `RunSeconds` 360.
- `architecture-mediastation.md` -- AD-7 `media`; AD-13: przebieg, ustalenie z 17 startów, decyzja i pomiar.

**Przegląd (thorough: blind-hunter, edge-case-hunter, verification-gap, intent-alignment).** 22 ustalenia:
- 7 poprawek: 1 medium (`prepareClose` przy Back `false` na `/watch`) i 6 low (kolejność `ActivateWindow` i `hello` w skrypcie, kontrola `profiles` przy `skipped`, tekst „przed pierwszym `pageActionDelivered`”, przesadzone zdanie o bramce, linia pomiaru AD-13 i rozbieżne czasy).
- 1 odroczone: `videoHeight` przy filmach panoramicznych (maybe-false, medium niesprawdzone).
- 14 odrzuconych, z powodami w Review Triage Log. Low: łatka EME w produkcji z wyboru AD-7, „nie dotyczy” przy `errorScreen`, koniec poza `browse`, porażka `ActivateWindow` (dwa wiersze), wyścig terminu runnera, budżet a `stoppingTimeout`, wysokość w raporcie, zrzut przy `watch`, spóźnione `paused` (dwa wiersze). False: nieznane komendy runnera, krok `profile` przed `search`, notatka w `smokeReport`.
- Lens verification-gap: brak luk.

**Follow-up review:** `false` (poprawione: high 0, medium 1, low 6).

**Weryfikacja (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-11-05, po poprawkach).**
- `dotnet build MediaStation.slnx -c Release`: 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release`: 2687/2687; 172 testy `SmokeFlowTests*` uruchomione też osobno, 0 pominiętych.
- `web`: `npm run typecheck` kod 0, `npm test` 39 plików, 1536/1536; `git status` bez zmian w plikach generowanych.
- `grep` z planu: brak trafień w źródłach.
- `tools/check-smoke.ps1 -Publish` (`PSModulePath` maszyny, `foreground.lock` nieobecny):
  - przed przeglądem: kod 0 (`smoke-evidence-20261105-185028`; run 1 `shown` z krokiem `profile`, 23 s; run 2 `skipped`, 18,6 s);
  - po poprawkach: kod 0, VERDICT PASS (`smoke-evidence-20261105-190840`; run 1 o 19:09:16 UTC, 19,2 s, i run 2 o 19:09:36 UTC, 19,7 s; oba `profileGate: skipped`, `steps: window,hello,play,quality,pause,back,stop`, `keySystem: com.microsoft.playready.recommendation.3000`, `maxHeight: 1080`, jeden `appLaunch`; REMARK: w tej serii krok `profile` nie był sprawdzony na żywo).
- Zrzuty `watching-1.png` i `watching-2.png` są w obu katalogach dowodów. Robione przy pierwszym `watch`, przed pierwszą klatką, więc zwykle czarne; klatkę odcinka pokazuje tylko `watching-2.png` serii 18:50.
- Krok `profile` z syntetycznym OK przeszedł na żywo raz (run 1 serii 18:50, `profileGate: shown`); przy `skipped` sprawdza go odbiór epiki na UM760.

**Ryzyka.**
- Konto jest prawdziwe: każdy przebieg gra od 0,5 do 6 s pierwszej karty, a punkt wznowienia wybiera Netflix (w serii 18:50 pozycja przeszła do ok. 94 s).
- Łatka EME jest wykrywalna przez `toString` (z wyboru, AD-7).
- Bramka `quality` czyta tylko wysokość obrazu (odroczone).
- W jednym przebiegu po `paused` przyszło jeszcze `playing` z tą samą pozycją, gdy automat był już w `Backing`.
- Zrzut przy `watch` zwykle nie pokazuje klatki.
