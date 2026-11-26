---
title: '--smoke zgłasza CdpUnavailable, PortInUse i ProfileInUse osobnymi kodami wyjścia, nie przechodzi przy różnicy Browser.getVersion i ma bramkę jakości odporną na panoramę'
type: 'feature'
ticket: 8
created: '2026-11-25'
status: built
baseline_revision: '93221f018658bda52a82258bfa4c8d52c42b598d'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred:
  - summary: >-
      `tools/check-smoke.ps1 -SelfTest` nie jest w `workflow.merge_checks` ani w żadnej kontroli, którą uruchamia merge.
    evidence: |-
      Samotest ma przypadki kodów 12-14, bramki jakości, wersji i celów OK i przechodzi w 5.1 i pwsh 7, ale tylko `Verification` planu 11.8 go woła. Regresja reguł nie zostanie zauważona w następnych ticketach. Poprawka to wpis w `_bmad/custom/fp-orchestrator.toml` (plik konfiguracji agentów), więc idzie do decyzji Ticket leada.
    location: >-
      _bmad/custom/fp-orchestrator.toml (merge_checks)
    severity: low
---

Maszyna planu: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone poleceniem z AGENTS.md 2026-11-25.

<intent-contract>

## Intent

**Problem:** `--smoke` kończy każdą porażkę kodem `SmokeFailed` (8), także `CdpUnavailable` (trigger planu C, AD-1), `PortInUse` i `ProfileInUse`, które host już zwraca jako `CommandFailed`. Smoke przechodzi mimo różnicy `Browser.getVersion`, bo host tylko ją loguje. Bramka `quality` patrzy tylko na `videoHeight >= 1080` (DW-121). OK z wynikiem `none` zużywają budżet 6 OK na ekran (DW-208). Przy wolnym modalu kolejne OK klikają tę samą kartę na zmianę z ringiem (DW-162). `pageActionResult` nie jest wiązany z `cmdId` dostarczonej akcji (DW-209). `tools/check-smoke.ps1` nie zna nowych kodów, nie ma `-SelfTest` i biegnie na danych użytkownika.

**Approach:** Trzy nowe wartości `ExitCode` po `ShellProcessFailed`. `SmokeFlow` mapuje na nie `ErrorCode` z `CommandFailed` startu. Host wysyła dwa nowe Eventy, które czyta tylko smoke, a Orchestrator ignoruje (wzór `PageMediaReported`): `BrowserVersionConfirmed` i `PageActionAnswered`. `media` dostaje opcjonalne `width`. `check-smoke.ps1` biegnie w całości we własnym data root (`install.json`), ma trzy żywe przypadki kodów i `-SelfTest`.

## Boundaries & Constraints

**Always:**
- Istniejące wartości `ExitCode` (0, 2, 3, 5–11) zostają bez zmiany. Nowe: `CdpUnavailable = 12`, `PortInUse = 13`, `ProfileInUse = 14`. `SmokeFailed` (8) zostaje na każdą inną porażkę, także `browserVersionMismatch`.
- Kod wyjścia idzie za pierwszym powodem porażki: tylko gdy pierwszy powód to `commandFailed` komendy startu z jednym z trzech `ErrorCode`, kod to jego odpowiednik. Porażka stopu po nim zostaje w `stopFailure` i nie zmienia kodu.
- `SupervisorBackoff.ShouldRestart` daje `true` dla 12, 13 i 14: to kody tylko trybu `--smoke`, dziecko `--supervise` ich nie zwraca, więc nie są „intended” (2026-11-25 (auto)).
- Nowe pola kontraktu są wstecznie zgodne (AD-7: „Pola dodaje się wstecznie zgodnie”): `PageMedia.Width` jest opcjonalne (`int? Width = null`), brak pola to `null`. PageRuntime zawsze je wysyła.
- Bramka `quality`: ostatni `media` ma `Height >= 1080` albo `Width >= 1920` (`MinWidth`), i znany `keySystem`. `Width` `null` daje regułę tylko z wysokością. `resolutionTooLow`, gdy żadne z dwóch.
- Kontrola w całości we własnym data root: kopia publikacji w `<tmp>\app\current`, `<tmp>\app\install.json` z `dataRoot` `<tmp>\data`, własny config (`Write-CheckConfig`), własny `cdpPort` spoza `apps.json` użytkownika, własny profil w `<tmp>\data\profiles\netflix`. Pełny przebieg grający używa kopii profilu Netflixa użytkownika (`Copy-NetflixProfile`, tylko odczyt źródła). `<tmp>` z kopią profilu (ciasteczka konta) jest usuwany w `finally`.
- Kontrola zabija tylko procesy, które sama uruchomiła, albo przeglądarki na profilach pod `<tmp>`.

**Never:**
- Zmiana znaczenia istniejących kodów wyjścia, `ErrorCode` albo listy metod CDP AD-1.
- Start, blokada albo zabicie Edge na `%LOCALAPPDATA%\MediaStation\profiles\netflix` użytkownika; zapis w `config\` użytkownika; instalacja do `%LOCALAPPDATA%\Programs\MediaStation`; zadanie Task Scheduler; certyfikaty i polityki Edge/systemu (wyłączenie CDP to plik `Local State` we własnym profilu kontroli, jak scenariusz E `check-browserhost-errors.ps1`).
- Zmiany w `web/page/drivers/netflix/` (DW-162 rozwiązuje `SmokeFlow`, nie driver) i w skryptach `check-netflix-*`.
- Logika Orchestratora dla nowych Eventów: zostają w gałęzi `_ => OrchestratorResult.None`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Port zajęty | `CommandFailed{1, PortInUse}` w `Starting` | stop, raport `failure: commandFailed`, `errorCode: portInUse`, kod 13 | stop bez sesji daje `CommandCompleted` |
| Profil zajęty | `CommandFailed{1, ProfileInUse}` | jak wyżej, `profileInUse`, kod 14 | — |
| CDP niedostępne | `CommandFailed{1, CdpUnavailable}` | jak wyżej, `cdpUnavailable`, kod 12; stop zamyka żywą przeglądarkę | — |
| Inny `ErrorCode` startu | `Unexpected` | kod 8 | — |
| Pierwszy powód inny | `helloTimeout`, potem stop `CommandFailed` | kod 8 | — |
| Wersja różna | `BrowserVersionConfirmed{expected 156.0.4314.42, actual 157.0.1.2, Mismatch: true}` | porażka `browserVersionMismatch`, kod 8, raport niesie obie wersje | pierwszy powód wygrywa |
| Wersja nieznana | `Expected` albo `Actual` `null`, `Mismatch: false` | przebieg idzie dalej; raport niesie `null` | — |
| Panorama | `playing`, `media{1920x800, keySystem}` | krok `quality`, przebieg przechodzi | — |
| Za mało | `media{1280x534}` albo `{1280x720}` do terminu | `resolutionTooLow` | — |
| Stary PageRuntime | `media` bez `width`, `height 800` | `resolutionTooLow` (tylko wysokość) | brak pola to nie `payload` |
| OK bez skutku | OK na `browse`, `PageActionAnswered{cmdId, none}` | OK nie liczy się do `MaxOksPerScreen` | brak odpowiedzi: OK się liczy |
| Klik karty | OK na `browse`, odpowiedź `card` | następne OK tej wizyty nie wcześniej niż `CardOpenWait` (10 s) od odpowiedzi | po terminie OK idą jak dziś |
| Spóźniona odpowiedź | `PageActionAnswered` dla OK poprzedniej wizyty ekranu | nic się nie zmienia (DW-209) | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Cli/ExitCode.cs` -- enum kodów; doc w `<remarks>` mówi, że epika dopisze trzy kody smoke.
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:28` -- `ShouldRestart`: lista „intended”; bez zmiany kodu, tylko doc o 12–14.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- automat. `HandleStarting` (`CommandFailed` startu → `_errorCode`, `Fail("commandFailed")`), `Finish` (dziś zawsze `SmokeFailed`), `WakeNavigating` (`_oksOnScreen`, `MaxOksPerScreen`), `OnNavigationScreen` (nowa wizyta), `CheckWatching`/`WatchingFailure` (`MinHeight`), `OnMedia` (`_maxHeight`), `SmokeReport.ToLogData`. `Ok()` nadaje `cmdId` z `_nextCmdId`.
- `src/MediaStation.Core/Contracts/Messages.cs` -- Eventy; wzór: `PageMediaReported` (l. 176–179, „Czyta go tryb `--smoke`; Orchestrator go ignoruje”).
- `src/MediaStation.Core/Contracts/MessageTypes.cs` -- rejestr `All`; nowe Eventy trzeba dopisać (eksport schematu, AD-16).
- `src/MediaStation.Core/Contracts/PageMessages.cs:584` -- `PageMedia(int Height, string? KeySystem)`; `ReadMedia` (l. 327) waliduje pola.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:120` -- `ConfirmVersionAsync`: porównanie `BrowserVersion.Changed(session.BrowserVersion, actual)`, log `browserVersionMismatch`/`browserVersionUnconfirmed`. Biegnie przed `Page.navigate`, więc Event wysłany tu jest w kolejce przed `CommandCompleted` startu.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:225` -- `OnActionResult`: dziś tylko log `pageActionResult {appId, cmdId, target}`; l. 116–122 log `pageMedia` i `PageMediaReported`.
- `src/MediaStation.App/Hosts/Browser/BrowserVersion.cs` -- `Format` (`unknown` dla `null`), `Changed`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:71–81` -- kolejność preflightu: najpierw profil (`profileInUse`), potem port (`portInUse`); log `browserStartFailed` (`warn`).
- `src/MediaStation.App/Smoke/SmokeMode.cs` -- zapisuje `smokeReport` i `shutdown((int)report.ExitCode)`; bez zmiany logiki, kod idzie z raportu.
- `web/page/runtime/media.ts` -- `watchMedia`: para `height`+`keySystem`; dodać `videoWidth`. Test: `web/page/runtime/media.test.ts`. Typ z `web/contracts/generated/page-media.ts` (generowany, `npm run contracts`).
- `tools/check-smoke.ps1` -- dziś: dane użytkownika (`$profilesRoot`, `$appsPath`), kroki 1–4, `Get-LastScreenTargets` (l. 272, kolejność w logu), `Test-LiveRun` (l. 371 `pageMedia height>=1080`, l. 409 `maxHeight`). Brak `-SelfTest`.
- `tools/check-browserhost-adopt.ps1:186–205, 1001–1005` -- wzór własnego data root: `$tmp`, `app\current`, `install.json`, `Write-CheckConfig`, `Get-FolderHash` configu użytkownika, `Get-UserLogStartProblems`.
- `tools/check-browserhost-errors.ps1:404` -- wzór `CdpUnavailable`: `Local State` `{"devtools":{"remote_debugging":{"allowed":false}}}` w profilu kontroli; scenariusze C (listener) i D (obca Edge).
- `tools/MediaStation.Checks.psm1` -- reuse: `Write-CheckConfig`, `Get-InstallJsonProblems`, `Get-UserLogStartProblems`, `Copy-NetflixProfile`, `Get-FolderHash`, `Start-CheckBrowser` (własna Edge, odmawia portu z `apps.json` użytkownika), `Test-TcpPortListening`, `Get-UserCdpPorts`, `Wait-ForegroundLock`, `Get-RunEntries`, `Stop-ProcessesUnder`.
- `tools/check-run-entries.ps1:194+` -- testuje `Get-LastScreenTargets` z AST `check-smoke.ps1` na syntetycznych wpisach; po zmianie funkcji przypadki dostają `cmdId`.
- `tools/check-checks-module.ps1:294–299, 408` -- `check-smoke.ps1` jest na liście kontroli z `Wait-ForegroundLock` przed top-level `Get-Process MediaStation` i na liście `Set-ChecksPSModulePath`; tej kolejności nie psuć.
- Testy: `tests/MediaStation.Core.Tests/ExitCodeTests.cs` (przypięta lista), `SupervisorBackoffTests.cs:113–126`, `SmokeFlowTests*.cs`, `SmokeModeTests.cs` (fałszywy host, `Run.Execute`), `BrowserHostTests.Smoke.cs`, `BrowserHostTests.PageMessages.cs`, `CoreMessageContractTests.cs`, `OrchestratorPlaybackTests.cs` (wzór testu „Orchestrator ignoruje `PageMediaReported`”).

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- dodać `CdpUnavailable = 12`, `PortInUse = 13`, `ProfileInUse = 14` z doc (tylko `--smoke`, źródło `ErrorCode` startu, supervisor je restartuje); `<remarks>` bez „dokłada”. -- Done when 4.
- [x] `src/MediaStation.Core/Supervise/SupervisorBackoff.cs` -- tylko doc `ShouldRestart`: 12–14 to kody smoke, nie „intended”. -- decyzja (auto).
- [x] `src/MediaStation.Core/Contracts/Messages.cs`, `MessageTypes.cs` -- Eventy `BrowserVersionConfirmed(string AppId, string? Expected, string? Actual, bool Mismatch)` i `PageActionAnswered(string AppId, long CmdId, PageActionTarget Target)`, z doc jak `PageMediaReported`; oba w `MessageTypes.All`. -- jedno źródło porównania wersji (`BrowserVersion.Changed` w hoście).
- [x] `src/MediaStation.Core/Contracts/PageMessages.cs` -- `PageMedia(int Height, string? KeySystem, int? Width = null)`; `ReadMedia`: `width` `null`/brak albo całkowite ≥ 0, inaczej `payload`. -- DW-121.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs` -- `ConfirmVersionAsync` na każdej ścieżce bez anulowania wysyła `BrowserVersionConfirmed` (wersje przez `BrowserVersion.Format`, ale `null` zamiast `unknown`; `Mismatch` = `Changed`). Logi bez zmiany. -- AD-13.
- [x] `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs` -- `OnActionResult` po logu wysyła `PageActionAnswered`; log `pageMedia` dostaje `width`. -- DW-208, DW-209.
- [x] `src/MediaStation.Core/Smoke/SmokeFlow.cs` -- (a) `Finish`: mapowanie kodu wg Boundaries; (b) `BrowserVersionConfirmed` (dowolna faza przed `Stopping`): zapis obu wersji, `Mismatch` → `Fail("browserVersionMismatch")`; (c) numer wizyty ekranu nawigacji i mapa `cmdId` OK → wizyta; `PageActionAnswered` dla OK bieżącej wizyty w `Navigating`: `none` zwraca OK do budżetu, `card` na `browse` przesuwa `_nextTick` na co najmniej `now + CardOpenWait` (`public static readonly TimeSpan CardOpenWait = 10 s`); odpowiedź innej wizyty nic nie zmienia; (d) `MinWidth = 1920`, bramka i `WatchingFailure` wg Boundaries, `_maxWidth`; (e) `SmokeReport`: pola `MaxWidth`, `BrowserVersionExpected`, `BrowserVersionActual` w `ToLogData` (`maxWidth`, `browserVersionExpected`, `browserVersionActual`); doc klasy i stałych. -- Done when 4, DW-121/162/208/209.
- [x] `web/page/runtime/media.ts`, `media.test.ts` -- fakt `{height, width: videoWidth, keySystem}`; zmiana trójki daje nowy fakt; gdy `videoWidth` nie jest liczbą całkowitą ≥ 0, fakt nie idzie, tak samo jak przy złym `height`. -- DW-121.
- [x] `tests/MediaStation.Core.Tests/` -- `ExitCodeTests` (lista z 12–14), `SupervisorBackoffTests` (12–14 restartują), `SmokeFlowTests*` (każdy wiersz macierzy), `SmokeModeTests` (fałszywy host z każdym z trzech `ErrorCode` → `shutdown` z 12/13/14 i jeden `smokeReport` z `errorCode`; `Unexpected` → 8; różnica wersji → 8 z obiema wersjami), `BrowserHostTests.Smoke`/`PageMessages` (oba Eventy, kolejność `BrowserVersionConfirmed` przed `CommandCompleted` startu, `width` w `ReadMedia`), `CoreMessageContractTests`, `OrchestratorPlaybackTests` (Orchestrator ignoruje oba Eventy: bez zmiany snapshotu i komend).
- [x] `tools/check-smoke.ps1` -- (1) cały przebieg we własnym data root wg Boundaries (`-CdpPort`, domyślnie 9233, zakres 9220-9238, żeby `<CdpPort>+1` też mieściło się w 9220-9239 z AD-11; odrzucony, gdy jest w `apps.json` użytkownika albo słucha); config kontroli: kafelek `netflix` (web, `service netflix`, `browser edge`, `cdpPort` kontroli) i `moonlight-pc` (moonlight, jak `tools/samples/config/apps.json`); hash `config\` użytkownika przed i po oraz `Get-UserLogStartProblems` jako problemy. (2) Nowy krok „error codes” przed przebiegami grającymi, na pustym profilu kontroli, każdy przypadek z jednym procesem `--smoke netflix`: `PortInUse` (TcpListener kontroli na `127.0.0.1:<cdpPort>`), `ProfileInUse` (`Start-CheckBrowser` na profilu kontroli, port `cdpPort+1`; odmowa `Start-CheckBrowser` to could not run tego przypadku z powodem; po przypadku zabić tylko drzewo tej Edge), `CdpUnavailable` (`Local State` z wyłączonym CDP); asercje w funkcji czystej `Get-ErrorCodeRunProblems -Entries -Code -ExitCode -ErrorCode -Launched`. (3) Przebiegi grające na kopii profilu; `pageMedia` i `maxHeight` wg nowej bramki (`height >= 1080` albo `width >= 1920`; w raporcie `maxHeight >= 1080` albo `maxWidth >= 1920`); raport z `browserVersionExpected` i `browserVersionActual` niepustymi i równymi (`System.Version`). (4) `Get-LastScreenTargets` wiąże wynik po `cmdId`: OK należy do wizyty, w której leży jego `pageActionDelivered`, a jego `target` to `pageActionResult` z tym `cmdId` w dowolnym miejscu logu. (5) `-SelfTest` przed preflightem: bez aplikacji, przeglądarki i konta; przypadki `Get-ErrorCodeRunProblems` dla 12, 13 i 14 (pass) i po jednym fail (kod 8, brak `smokeReport`, `appLaunch` przy `PortInUse`), bramka jakości (1920x800 pass, 1280x720 fail), `Get-LastScreenTargets` ze spóźnionym wynikiem po następnym `pageScreen`. (6) `.DESCRIPTION` i `.PARAMETER` po angielsku.
- [x] `tools/check-run-entries.ps1` -- przypadki `Get-LastScreenTargets` z `cmdId` na `pageActionDelivered` i `pageActionResult`, plus przypadek DW-209.
- [x] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` i `.memlog.md` -- AD-7 (`media` z `width`, tabela l. 257; `actionResult` z Eventem `PageActionAnswered`), AD-13 „Smoke” (kody 12–14 zbudowane, `browserVersionMismatch`, bramka z szerokością, `CardOpenWait`, budżet bez `none`, nowe pola raportu, kontrola we własnym data root), z dopiskiem `[ticket 11.8, 2026-11-25 (auto)]`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-121, DW-162, DW-208, DW-209: `status: closed` z linią `Update 2026-11-25 (auto), ticket 11.8: …`.

**Acceptance Criteria:**
- Given fałszywy host z `CommandFailed{PortInUse|ProfileInUse|CdpUnavailable}` startu, when `SmokeMode.RunAsync` kończy przebieg, then `shutdown` dostaje 13/14/12, a jedyny `smokeReport` ma `exitCode` 13/14/12 i `errorCode` `portInUse`/`profileInUse`/`cdpUnavailable`.
- Given `ExitCode`, when `dotnet test`, then przypięta lista ma wartości 0, 2, 3, 5–14, a `ShouldRestart(12..14)` daje `true`.
- Given izolowany data root i listener na `cdpPort` kontroli, when `MediaStation.exe --smoke netflix`, then proces kończy się kodem 13, log ma jeden `smokeReport {errorCode: portInUse, exitCode: 13}`, `browserStartFailed {reason: portInUse}` i nie ma `appLaunch`.
- Given Edge kontroli na profilu `<tmp>\data\profiles\netflix`, when `--smoke netflix`, then kod 14, jeden `smokeReport {errorCode: profileInUse}`, bez `appLaunch`, procesy profilu bez zmiany.
- Given profil kontroli z wyłączonym CDP w `Local State`, when `--smoke netflix`, then kod 12, jeden `appLaunch`, `cdpUnavailable` z `browserVersion`, jeden `smokeReport {errorCode: cdpUnavailable}`, a po końcu procesu na profilu kontroli nie ma przeglądarki.
- Given każdy przebieg kontroli, when się kończy, then hash `config\` użytkownika jest bez zmiany, log użytkownika nie ma `start` procesów kontroli, a `<tmp>` nie istnieje.
- Given `tools/check-smoke.ps1 -SelfTest`, when biegnie w Windows PowerShell 5.1 i w pwsh 7, then kończy się kodem 0 i wypisuje przypadki 12, 13 i 14.

## Implementation Notes

Zbudowane 2026-11-25 (Dev 11.8, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`).

- `ExitCode` 12-14 z doc; `SupervisorBackoff` bez zmiany kodu (doc), test pinuje restart 12-14.
- Eventy `BrowserVersionConfirmed` i `PageActionAnswered` (Messages.cs, MessageTypes.cs); host wysyła pierwszy z `ConfirmVersionAsync` na każdej ścieżce bez anulowania (`PostVersionConfirmed`, `null` zamiast `unknown`, `Mismatch` z `BrowserVersion.Changed`), drugi z `OnActionResult` po logu.
- `PageMedia(Height, KeySystem, int? Width = null)`: schemat ma `width` opcjonalne (`required` bez zmiany: `height,keySystem`); `ReadMedia` odrzuca `width` ujemne i niecałkowite jako `payload`.
- `SmokeFlow`: `_startErrorCode` ustawiane tylko, gdy start jest pierwszym powodem; `SmokeCodes` mapuje trzy `ErrorCode`; `_visit` i `_okVisits` (cmdId OK -> wizyta); `OnActionAnswered` (tylko `Navigating`, tylko ekran `browse`): `none` oddaje budżet, `card` ustawia `_nextTick >= now + CardOpenWait`; `ResolutionEnough()` dla bramki i `WatchingFailure`. `BrowserVersionConfirmed` w `Closing`/`Stopping` tylko zapisuje wersje.
- Decyzja (auto, 2026-11-25): `none` oddaje budżet tylko na `browse` (tytuł DW-208 mówi o `/browse`; na `modal` i `title` budżet `navigationStuck` zostaje nietknięty, żeby nie zmienić powodu porażki na `navigationTimeout`).
- `web/page/runtime/media.ts`: trójka `height`+`width`+`keySystem`; zła `videoWidth` to brak faktu. Testy jsdom (`bundle.dom.test.ts`, `playback.test.ts`) dostały `videoWidth`, bo jsdom daje 0.
- `tools/check-smoke.ps1` przepisany na własny data root (wzór `check-browserhost-adopt.ps1`), krok `error code 13/14/12`, `Get-ErrorCodeRunProblems`, `Test-QualityOk`, `Get-ReportVersionProblems`, `Get-LastScreenTargets` wiązany z `cmdId`, `-CdpPort` (9243; od próby 2 domyślnie 9233, zakres 9220-9238), `-SelfTest`. `appIconMissing` jest dozwolonym warn (kafelki kontroli nie mają ikon). Funkcje pomocnicze samotestu mają nazwy `New-*Entry`, bo `D`, `R` i `Del` to aliasy PowerShella (`Del` = `Remove-Item`).
- Zaskoczenia: (1) testy `BrowserHostTests` liczą Eventy hosta przez `Posted`; oba nowe Eventy dopisane do filtra w `BrowserHostTests.Support.cs` (jak `PageMediaReported`); (2) `OrchestratorLoopAdoptionWindowTests.Pause_and_close_deadlines_...` pada sporadycznie także na `93221f0` bez zmian ticketu (1 z 6 uruchomień), zapisane jako DW-324, nie bramkuje; (3) wszystkie DW z ticketu (121, 162, 208, 209) zamknięte w `deferred-work.md`.
- Nie uruchomiono (E2E, osobny etap): żywy `tools/check-smoke.ps1 -Publish`, w tym trzy żywe przypadki kodów 12-14 i przebiegi grające. Kod kroku `error code` jest sprawdzony tylko samotestem i parsowaniem w 5.1 i pwsh 7.

## Plan Change Log

## Review Triage Log

### 2026-11-25 — Review pass
- verdicts: 25 findings — high 0, medium 0, low 11, false 14, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind 1: stop ściga się ze startem przy `browserVersionMismatch` — to zamierzone zachowanie z Design Notes (jak `webdriverDetected`): host obsługuje stop w trakcie startu (`stoppedDuringStart`, test `BrowserHostTests` ze wstrzymanym `Page.navigate`), a porażka ma przerwać nawigację.
  - `[false]` `[reject]` Blind 2: „raz na start” może nie być prawdą — `ConfirmVersionAsync` ma jednego wołającego (`BrowserHost.Cdp.cs:58`, ścieżka startu); reconnect i adopcja go nie wołają.
  - `[low]` `[reject]` Blind 3: zła `videoWidth` gubi cały fakt `media` — plan (Tasks, `media.ts`) każe tak zrobić, jak przy złym `height`; `videoWidth` przeglądarki jest zawsze liczbą całkowitą ≥ 0, więc skutek jest teoretyczny, a poprawka to nowa gałąź z polem opcjonalnym.
  - `[low]` `[patch]` Blind 4: nowe doc-komentarze po polsku wbrew polityce języka (kod i komentarze po angielsku od 2026-11-07) — przetłumaczone nowe składowe (Eventy, `MinWidth`, `CardOpenWait`, parametry raportu, `PageMedia.Width`, komentarze testów i `media.ts`); istniejące polskie akapity, w których zmieniono tylko zdanie, zostają.
  - `[low]` `[reject]` Blind 5: `none` zdejmuje limit OK na `browse` — granicą jest `NavigateTimeout` 60 s (porażka `navigationTimeout` z celami OK w kontroli); tak każe DW-208, bez szkody.
  - `[low]` `[reject]` Blind 6: `_okVisits` nie jest czyszczony — najwyżej kilkanaście wpisów w przebiegu trwającym do 6 min, a odpowiedzi na innych ekranach usuwają wpis.
  - `[low]` `[patch]` Blind 7: luki testów — brak testu `width: null` w hoście i brak testu faktu wersji w `Closing`; dodane `Media_without_a_width_is_accepted_with_a_null_width` i `A_version_fact_that_comes_while_the_run_closes_...`. Część o niezgodności schematów jest fałszywa: `required` (`height,keySystem`) i `properties` (`height,keySystem,width`) to dwa różne testy i oba przechodzą.
  - `[low]` `[reject]` Blind 8: po twardym zabiciu kontroli kopia ciasteczek zostaje w `%TEMP%` — normalna ścieżka usuwa `<tmp>` w `finally`, a pozostałość to konto tego samego użytkownika na tej samej maszynie; sprzątanie starych katalogów przy starcie to nowa logika z ryzykiem usunięcia katalogu równoległego przebiegu. Ryzyko zapisane w residual risks.
  - `[low]` `[defer]` Blind 9: `-SelfTest` nie jest w żadnej bramce — poprawka to wpis w `_bmad/custom/fp-orchestrator.toml` (plik konfiguracji agentów), więc zapisane w `deferred` i w `Open` handoffu.
  - `[false]` `[reject]` Blind 10: inni konsumenci kodu 8 i brak dokumentacji — `grep` po `tools`, `src` i `tests` nie znajduje innego czytelnika kodów `--smoke` poza `check-smoke.ps1`; AD-7, AD-13, memlog i DW 121/162/208/209 są zaktualizowane (pliki w `_bmad-output` nie weszły do pliku diff przeglądu, więc soczewki ich nie widziały).
  - `[low]` `[patch]` Blind 11: wyjątek w `-Prepare` przypadku kodu (np. `TcpListener.Start()`) kończy cały skrypt — `Test-ErrorCode` łapie teraz wyjątek `-Prepare` i robi z niego `notApplicable` tego przypadku (ten sam korzeń co Edge 4).
  - `[false]` `[reject]` Blind 12: doc `ExitCode.cs` bez wyjaśnień — doc każdego z trzech kodów podaje źródło (`ErrorCode` komendy startu), tryb (`--smoke`) i skutek dla supervisora; to wystarcza, a notka z numerem ticketu jest zwykłym śladem w repo.
  - `[low]` `[reject]` Edge 1: wolna odpowiedź `none` (po 3 s) zgubi zwrot budżetu i da fałszywe `navigationStuck` — `actionResult` wraca z drivera w ms po kliknięciu, a okno 3 s jest o rząd większe; jeśli wystąpi, kontrola wypisze cele OK.
  - `[low]` `[reject]` Edge 2: odpowiedź `card` po wysłaniu następnego OK — j.w.; następny OK idzie 3 s po poprzednim, a odpowiedź przychodzi w ms.
  - `[low]` `[reject]` Edge 3: j.w. jak Blind 3 (zła `videoWidth` gubi fakt) — ten sam powód odrzucenia.
  - `[low]` `[patch]` Edge 4: `TcpListener.Start()` rzuca po sprawdzeniu blokerów i przerywa kroki 14, 12 i przebiegi grające — poprawione razem z Blind 11 (`try/catch` wokół `-Prepare`).
  - `[low]` `[patch]` Edge 5: nieczytelny `apps.json` użytkownika daje pustą listę portów — `check-smoke.ps1` kończy teraz jako could not run z powodem.
  - `[false]` `[reject]` Edge 6: zajęty `-CdpPort` „może dać PASS” — `Get-CheckBlocker` zwraca powód, kroki 3-5 są `notApplicable`, a werdykt z `notApplicable` to kod 2, nigdy 0; kroki 1 i 2 biegną dalej, jak w poprzedniej wersji skryptu przy zajętym porcie.
  - `[false]` `[reject]` Intent 1 (mapowanie w `SmokeFlow`, nie `SmokeMode`): ticket opisuje skutek (kod wyjścia z raportu), `SmokeMode` bierze kod z `report.ExitCode`; decyzja planu, test `SmokeModeTests` sprawdza `shutdown` z 12/13/14.
  - `[false]` `[reject]` Intent 2 (kontrola we własnym data root, nie na `profiles\netflix` użytkownika): zamierzone — brief Ticket leada i `Never` planu zabraniają dotykać profili i configu użytkownika; kody 12-14 są asercjonowane na prawdziwym `MediaStation.exe`.
  - `[false]` `[reject]` Intent 3 (różna ścisłość wersji: przepływ toleruje `null`, kontrola wymaga obu wersji w zaliczonym przebiegu): zamierzone — AD-13 mówi o różnicy, a nieznana wersja jej nie dowodzi; kontrola żywa wymaga wersji, bo jej Edge zawsze je zna.
  - `[false]` `[reject]` Intent 4 (DW-209 na dwóch powierzchniach: Event w przepływie i wiązanie w logu kontroli): zamierzone, oba miejsca czytały wynik bez `cmdId`.
  - `[false]` `[reject]` Intent 5 (DW-162 jako stałe 10 s po `card`, bez dowodu na żywo): decyzja planu z sondą 12.1; test na zegarze testowym, żywy tytuł to best-effort.
  - `[false]` `[reject]` Intent 6 (supervisor: tylko doc i testy dla 12-14): decyzja (auto) planu; nic do zmiany w kodzie.
  - `[false]` `[reject]` Intent 7 (bramka `quality` czyta ostatni `media`, `MaxWidth` tylko dla raportu): zgodne z istniejącą regułą ostatniej wysokości i z `Verification` planu.

### 2026-11-26 — Review pass (próba 2 etapu dev, diff od `93221f0`: src, tests, tools, web)
- verdicts: 20 findings — high 0, medium 0, low 12, false 8, maybe-false 0 (4 wiersze `carried`)
- findings:
  - `[false]` `[reject]` `carried` Blind 1: stop ściga się ze startem przy `browserVersionMismatch` — wiersz Blind 1 z pierwszego przeglądu, kod bez zmiany.
  - `[low]` `[reject]` Blind 2: pole `errorCode` raportu może nie zgadzać się z kodem wyjścia, gdy pierwszy powód jest inny (`helloTimeout`, `errorCode PortInUse`, kod 8) — zamierzone: macierz planu ("Pierwszy powód inny": kod 8) każe kodowi iść za pierwszym powodem, a `errorCode` jest ostatnim `ErrorCode` komendy, jak przed zmianą; zmiana jego znaczenia to nowa gałąź bez wskazanej szkody.
  - `[low]` `[reject]` `carried` Blind 3: zła `videoWidth` gubi fakt `media` — wiersz Blind 3 z pierwszego przeglądu, ta sama odmowa.
  - `[false]` `[reject]` Blind 4: bramka `quality` bez progu wysokości przy `Width >= 1920` — reguła z ticketu ("wysokość albo szerokość", 1920x800); obraz 1920x300 nie występuje w kodowaniu Netflixa, a próg wysokości przepuszczałby panoramę gorzej, niż ticket każe.
  - `[low]` `[reject]` `carried` Blind 5: `none` zdejmuje limit OK na `browse` — wiersz Blind 5 z pierwszego przeglądu.
  - `[low]` `[patch]` Blind 6 (z Edge 3 i Edge 4, jedna przyczyna): `.DESCRIPTION` mówi, że kroki 3-5 sprawdzają blokadę przed każdym przebiegiem, a krok 3 woła `Get-CheckBlocker` raz dla trzech przypadków — poprawiony opis (krok 3 raz, przebiegi grające kroku 5 przed każdym przebiegiem); sprawdzanie przed każdym przypadkiem to nowa logika, a pomiar pauzy nie jest zaplanowany od 2026-11-05.
  - `[low]` `[reject]` `carried` Blind 7: kopia ciasteczek zostaje w `%TEMP%` po twardym zabiciu — wiersz Blind 8 z pierwszego przeglądu.
  - `[false]` `[reject]` Blind 8: kopia reguł `ConfigValidation` w `Get-CheckConfigProblems` ma przypięty test tylko zakresu portu — zakres ma test jednostkowy, a reszta reguł (kebab-case, `icon`, `host`) nie zmieni się bez zmiany `ConfigValidation`, a `-SelfTest` pilnuje ich kopii; nowe przypięcie to dodatkowa gałąź bez wskazanej szkody.
  - `[false]` `[reject]` Blind 9: test `The_smoke_check_script_keeps_its_ports_inside_the_range_of_ConfigValidation` "nic nie sprawdza" — `Loaded(...)` asercjuje brak błędów i typ `LoadedConfig`, więc rzuca przy błędzie walidacji; kruchość regexów jest `low`, a test pada głośno, gdy format się zmieni.
  - `[low]` `[reject]` Blind 10: brak `browserVersionExpected` w raporcie przy `cdpUnavailable` (timeout `Browser.getVersion` nie wysyła faktu) — zamierzone i przypięte testem `Get_version_reply_missing_at_the_deadline_posts_no_version_fact`; log `cdpUnavailable` niesie `browserVersion`.
  - `[false]` `[reject]` Blind 11: decyzja (auto) w komentarzu kodu, brak dokumentacji kodów 12-14, `Remove-Item Env:\__COMPAT_LAYER` bez komentarza — decyzja jest w `## Design Notes` planu i w AD-13 (zaktualizowane), a komentarz w kodzie ją powtarza; `__COMPAT_LAYER` ma wzór w `check-browserhost-adopt.ps1:1008` i w czterech innych kontrolach.
  - `[low]` `[reject]` Blind 12: `PageActionAnswered` leci przy każdym `actionResult` także poza `--smoke` — Event jest mały, Orchestrator go ignoruje (`OrchestratorPlaybackTests`), `PageMediaReported` robi tak samo; brak testu wybuchu zdarzeń to nowa infrastruktura bez wskazanej szkody.
  - `[low]` `[patch]` Edge 1: przypadek 14 porównuje pełną listę pidów Edge przed i po (procesy potomne wstają po `Start-CheckBrowser`), więc może dać fałszywe `processes changed` — to prawdopodobna przyczyna zmiany listy z próby 1 E2E; poprawione: dla przypadku z przeglądarką kontroli sprawdza się, że jej proces główny (`rootPid`) żyje po przebiegu, a pełne porównanie zostaje dla przypadku 13 (brak przeglądarki).
  - `[low]` `[reject]` Edge 2: sześć OK `card` z `CardOpenWait` 10 s przekracza 60 s `NavigateTimeout`, więc porażka to `navigationTimeout`, nie `navigationStuck` — to nadal porażka z celami OK w kontroli, a poprawka to nowa gałąź w automacie.
  - `[low]` `[patch]` Edge 3: blokada pierwszeństwa nie jest sprawdzana przed każdym przypadkiem kroku 3 — ta sama przyczyna co Blind 6, poprawiony opis.
  - `[low]` `[patch]` Edge 4: opis "kroki 3-5 sprawdzają ponownie przed każdym przebiegiem" jest nieprawdziwy dla kroku 3 — ta sama przyczyna co Blind 6, poprawiony opis.
  - `[false]` `[reject]` Edge 5: `BrowserVersion.Changed` wołane dwa razy w hoście — oba wywołania czytają `session.BrowserVersion` tej samej sesji w wątku startu, więc wyniki nie różnią się.
  - `[low]` `[reject]` Edge 6: ponowne `pageActionDelivered` tego samego `cmdId` podwoi cel OK w tekście problemu — host nie dostarcza akcji drugi raz pod tym samym `cmdId`, a skutek to tylko tekst problemu.
  - `[false]` `[reject]` Edge 7: kontrola nie sprawdza już prawdziwego `apps.json` użytkownika — zamierzone: brief Ticket leada i `Never` planu zabraniają dotykać configu i profilu użytkownika; prawdziwy config sprawdza epic acceptance na UM760.
  - `[false]` `[reject]` Intent (odczyty A-F, rozbieżność powierzchni): zamierzone i zapisane w wierszach `Intent 1-7` pierwszego przeglądu: kontrola we własnym data root zamiast `profiles
etflix` użytkownika, mapowanie w `SmokeFlow`, wersja przez Event hosta, brak testu pełnego mismatchu przez prawdziwego hosta (pokrycie testami hosta i `SmokeMode`).
  - Verification gap: soczewka zgłosiła "No verification gaps found" — brak wiersza.

### 2026-11-26 — Review pass (próba 3 etapu dev, przebieg follow-up, diff od `93221f0`: cały branch, 275 kB)
- verdicts: 19 findings — high 0, medium 0, low 15, false 4, maybe-false 0 (12 wierszy `carried`)
- findings:
  - `[low]` `[reject]` `carried` Blind 1: zła `videoWidth` gubi fakt `media` — wiersz Blind 3 z pierwszego przeglądu, ta sama odmowa.
  - `[low]` `[patch]` Blind 2: nowe komentarze po polsku wbrew polityce języka, a wpis triage mówi, że nowe składowe są przetłumaczone — prawda dla `ResolutionEnough` (doc) i komentarza przy bramce `quality` w `SmokeFlow.cs`; przetłumaczone na angielski. Pozostałe wskazane linie to zdania dopisane do istniejących polskich akapitów albo komentarzy (`ExitCode.cs`, klasa `SmokeFlow`, `PageMessages.cs`, `media.ts`, `BrowserHostTests.Support.cs`, `OrchestratorPlaybackTests`), które AGENTS.md zostawia w spokoju, gdy zmiana jest mała.
  - `[low]` `[reject]` Blind 3: DW-121, DW-162 i DW-208 zamknięte bez dowodu na żywo — "Done when" i `Verify` ticketu żądają testów jednostkowych i samotestu; wpisy DW zapisują otwarcie, co zmierzy zbiorczy odbiór na UM760 (tytuł 2.39:1, wolny modal), więc nic nie jest ukryte; ponowne otwarcie wpisów to decyzja o zakresie, nie poprawka.
  - `[low]` `[reject]` `carried` Blind 4: `errorCode` raportu może nie zgadzać się z kodem wyjścia — wiersz Blind 2 z przeglądu próby 2.
  - `[low]` `[reject]` `carried` Blind 5: `none` zdejmuje limit OK, a `card` wydłuża czas do `navigationTimeout` — wiersze Blind 5 (pierwszy przegląd) i Edge 2 (próba 2).
  - `[false]` `[reject]` `carried` Blind 6: bramka `quality` bez progu wysokości przy `Width >= 1920` — wiersz Blind 4 z próby 2; część o mieszaniu klatek: `MaxHeight` i `MaxWidth` w raporcie to informacja dla czytelnika (maksima), a bramka ma regułę ostatniej klatki, tak jak przed ticketem.
  - `[low]` `[reject]` Blind 7: `_okVisits` nie jest czyszczony, a wpis triage twierdzi, że odpowiedzi na innych ekranach go usuwają — twierdzenie jest nieprecyzyjne (`OnActionAnswered` wraca przed `Remove`, gdy ekran to nie `browse`), ale skutek jest zerowy: wpis powstaje tylko przy wysłanym OK (`SmokeFlow.cs:588`), liczba OK jest ograniczona budżetem ekranu i czasem przebiegu (do 6 min), a słownik żyje jeden przebieg `--smoke`; nie ma wskazanej szkody.
  - `[false]` `[reject]` `carried` Blind 8: nieznana wersja przechodzi smoke bez sygnału — wiersz Intent 3 z pierwszego przeglądu (AD-13: nieznana wersja nie dowodzi różnicy; kontrola żywa wymaga obu wersji).
  - `[low]` `[reject]` `carried` Blind 9: kopia ciasteczek zostaje w `%TEMP%` po twardym zabiciu — wiersz Blind 8 z pierwszego przeglądu.
  - `[low]` `[defer]` `carried` Blind 10: `-SelfTest` poza `merge_checks` i słabe przypięcie reguł configu — pierwsza część to wiersz Blind 9 z pierwszego przeglądu (już w `deferred`), druga to wiersze Blind 8 i 9 z próby 2 (zakres portu ma test, reszta reguł ma kopię w `-SelfTest`).
  - `[false]` `[reject]` Blind 11: poprawka DW-324 (`TimerIdAfter<SendPagePause>`) może zostawić wyścig, gdy opuszczenie przy adopcji też wyśle `SendPagePause` — `BeginLeave` przy adopcji dostaje `sendPause: false` (`Orchestrator.Leave.cs`, komentarz DW-189), a zrzut komend z diagnostyki we wszystkich porażkach miał jedno `SendPagePause`, po `LaunchApp` i przed `pause:3`; `SendPagePause` pojawia się tylko od `Home` w tym teście. Zmiana testu jest w zakresie briefu próby 3 (merge check).
  - `[low]` `[reject]` Blind 12: wpis metryk budowy 11.8 kończy się na E2E próby 2, a `deferred-work.md` nie ma końcowego znaku nowej linii — metryki zapisuje Ticket lead (`scripts/build_metrics.py`) po etapach, nie dev; brak końcowego newline w `deferred-work.md` jest stanem sprzed zmiany (plik tak się kończył).
  - `[low]` `[reject]` `carried` Edge 1: blokada pierwszeństwa nie jest sprawdzana przed każdym przypadkiem kroku 3 — wiersze Blind 6, Edge 3 i Edge 4 z próby 2 (opis poprawiony, pomiar pauzy niezaplanowany od 2026-11-05).
  - `[low]` `[reject]` Edge 2: `_okVisits` — jak Blind 7.
  - `[low]` `[reject]` `carried` Edge 3: `none` bez limitu zwrotów przenosi porażkę na `navigationTimeout` — wiersze Blind 5 i Edge 2.
  - `[low]` `[reject]` `carried` Edge 4: seria odpowiedzi `card` z `CardOpenWait` przekracza 60 s — wiersz Edge 2 z próby 2.
  - `[low]` `[reject]` `carried` Edge 5: zła `videoWidth` gubi fakt `media` — jak Blind 1.
  - `[low]` `[patch]` Gap 1: żaden test hosta nie sprawdza faktu `BrowserVersionConfirmed` przy nieznanej wersji oczekiwanej (`ExeVersion = null`) i znanej rzeczywistej, więc regresja flagi `Mismatch` (nieznana wersja jako różnica) przeszłaby testy — dodany test `Unknown_expected_version_is_posted_with_the_actual_one_and_no_mismatch` w `BrowserHostTests.Cdp.cs` (przechodzi). Inne zdania soczewki (skrypty PowerShell objęte tylko `-SelfTest`) zgodne z repo, bez wiersza.
  - `[false]` `[reject]` `carried` Intent (odczyty A-F, rozbieżność powierzchni, w tym mapowanie w `SmokeFlow`, kontrola we własnym data root, wersja przez Event hosta, `width` jako nowe pole, zmiana testu DW-324 poza treścią ticketu): zamierzone i zapisane w wierszach `Intent 1-7` pierwszego przeglądu; test DW-324 to zakres briefu próby 3.

## Design Notes

Decyzje (2026-11-25 (auto), Plan 11.8):
- Nowe kody 12–14 w kolejności z ticketu; nie są „intended” dla supervisora, bo dziecko `--supervise` ich nie zwraca, a zatrzymanie supervisora na kodzie, którego dziecko nie daje, byłoby błędem bez sygnału.
- Wersja przez Event z gotowym `Mismatch`: porównanie po `System.Version` zostaje w jednym miejscu (`BrowserVersion.Changed`). Porażka od razu w `Starting`, jak `webdriverDetected`; stop w trakcie startu host obsługuje (`stoppedDuringStart`). `browserVersionUnconfirmed` nie jest porażką: AD-13 mówi o różnicy, a nieznana wersja jej nie dowodzi.
- DW-121 szerokością 1920 zamiast pomiaru: stream 720p ma `videoWidth` 1280, więc reguła „wysokość albo szerokość” nie przepuszcza niższej jakości. Czy Netflix koduje pasy w obrazie, nie jest zmierzone; żywy tytuł 2.39:1 to best-effort i zbiorczy odbiór na UM760.
- DW-162 w `SmokeFlow`, nie w driverze: driver służy też pilotowi, a zmiana `web/page/drivers/netflix/` uruchamia ciężkie kontrole. `CardOpenWait` 10 s: sonda 12.1 z `/graphql` wstrzymanym 8 s przeszła, a utracony klik kosztuje 10 s z 60 s nawigacji.
- Cała kontrola we własnym data root z kopią profilu, bo brief Ticket leada zakłada „copied profile, own tile and `cdpPort`”, a dzisiejszy skrypt pracuje na profilu i configu użytkownika; wzór 11.5/11.6 (DW-322).

Mapowanie kodu w `Finish` (szkic; `_startErrorCode` to `ErrorCode` z `CommandFailed` komendy startu, a `SmokeCodes` to statyczny słownik trzech par `ErrorCode` → `ExitCode`):

```csharp
var code = (_failure, stopFailure) switch
{
    (null, null) => ExitCode.Ok,
    ("commandFailed", _) when _startErrorCode is { } e && SmokeCodes.TryGetValue(e, out var c) => c,
    _ => ExitCode.SmokeFailed,
};
```

## Verification

**Commands:**
- `dotnet test` -- expected: wszystkie testy przechodzą; gdy pada tylko `ForegroundTextSinkNotepadTests` (gałąź nie dotyka tego kodu), zapisać nazwy i powtórzenia, to nie bramkuje.
- `cd web && npm run contracts && npm run typecheck && npm test` -- expected: exit 0 (`npm ci` tylko przy zmianie `package-lock.json`).
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -SelfTest` i `pwsh -NoProfile -File tools/check-smoke.ps1 -SelfTest` -- expected: exit 0, przypadki 12, 13, 14.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-run-entries.ps1`, `pwsh -NoProfile -File tools/check-checks-module.ps1`, `pwsh -NoProfile -File tools/check-run-entries.ps1` -- expected: każdy exit 0.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` na bieżącej maszynie -- expected: kroki 1–3 pass; krok „error codes” pass we wszystkich trzech przypadkach (kod 13 `PortInUse`, 14 `ProfileInUse`, 12 `CdpUnavailable`, każdy z jednym `smokeReport`); przebiegi grające pass albo notApplicable z powodem (`limit`, brak sesji Netflixa w kopii profilu); w `steps.jsonl` przy przebiegu grającym `maxHeight`, `maxWidth` i obie wersje przeglądarki. Pełny przebieg z odtworzeniem to best-effort; gdy nie wychodzi z powodu konta, zapisać go jako not applicable dla zbiorczego odbioru na UM760.
- Gałąź `browserVersionMismatch` i tytuł panoramiczny nie wystąpią na żywo: zapisać je w E2E jako nieobjęte na żywo, z dowodem z testów jednostkowych.

## Auto Run Result

Status: ready-for-dev (2026-11-25, Plan 11.8, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`). Wywołanie `11.8 full. Halt after planning.`: plan przeszedł bramkę Ready for Development i przebieg zatrzymał się po kroku 2. Kod nie jest zmieniony. Ostrzeżenie `oversized`: plan łączy kody wyjścia, wersję przeglądarki i cztery wpisy DW, bo ticket je łączy.

### Dev 11.8 (2026-11-25, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`)

Status: built. Wywołanie `11.8 full`.

**Zmiana.** `ExitCode` ma `CdpUnavailable` 12, `PortInUse` 13 i `ProfileInUse` 14. `SmokeFlow` mapuje na nie `ErrorCode` komendy startu, gdy to pierwszy powód porażki (porażka stopu po nim nie zmienia kodu; inne powody zostają przy 8). Host wysyła dwa Eventy czytane tylko przez smoke: `BrowserVersionConfirmed` (jedno porównanie `BrowserVersion.Changed`, przed `CommandCompleted` startu; `Mismatch` daje porażkę `browserVersionMismatch`, raport niesie obie wersje) i `PageActionAnswered` (odpowiedź `actionResult` z `cmdId`). `PageMedia` ma opcjonalne `width`, bramka `quality` to `height >= 1080` albo `width >= 1920`. DW-208: `none` na `browse` oddaje budżet; DW-162: po `card` następne OK po `CardOpenWait` (10 s); DW-209: odpowiedź wiązana z `cmdId` OK i jego wizytą. `tools/check-smoke.ps1` biegnie we własnym data root, ma krok `error code 13/14/12`, `-CdpPort` i `-SelfTest`.

**Pliki.**
- `src/MediaStation.Core/Cli/ExitCode.cs`, `Supervise/SupervisorBackoff.cs`: kody 12-14, doc o supervisorze.
- `src/MediaStation.Core/Contracts/Messages.cs`, `MessageTypes.cs`, `PageMessages.cs`: dwa Eventy, `PageMedia.Width`, odczyt `width`.
- `src/MediaStation.Core/Smoke/SmokeFlow.cs`: mapowanie kodu, wersja, bramka z szerokością, wizyty i odpowiedzi na OK, nowe pola `SmokeReport`.
- `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs`, `BrowserHost.PageMessages.cs`: wysyłka Eventów, `width` w logu `pageMedia`.
- `web/page/runtime/media.ts` i trzy pliki testów web: `videoWidth` w fakcie `media`.
- `tests/MediaStation.Core.Tests/`: `SmokeFlowTests.Resilience.cs` (nowy), `SmokeModeTests`, `ExitCodeTests`, `SupervisorBackoffTests`, `CoreMessageContractTests`, `BrowserHostTests.*`, `OrchestratorPlaybackTests`, `SmokeFlowTests*`.
- `tools/check-smoke.ps1` (przepisany), `tools/check-run-entries.ps1` (cele OK po `cmdId`).
- `_bmad-output/.../architecture-mediastation.md` i `.memlog.md` (AD-7, AD-13), `deferred-work.md` (DW-121, 162, 208, 209 zamknięte; DW-324 nowy).

**Przegląd (thorough, cztery soczewki).** 25 wpisów: high 0, medium 0, low 11, false 14. Patche (5 wpisów, wszystkie `low`): tłumaczenie nowych komentarzy na angielski, dwa nowe testy (`width: null`, fakt wersji w `Closing`), `try/catch` wokół `-Prepare` przypadku kodu, could not run przy nieczytelnym `apps.json`. Odroczone: 1 (`-SelfTest` poza `merge_checks`, plik konfiguracji agentów). Odrzucone: pozostałe, z powodami w `## Review Triage Log`. `followup_review_recommended: false`: patche tylko `low`.

**Weryfikacja (na UM760).**
- `dotnet test`: 4705 testów, wszystkie przechodzą poza `OrchestratorLoopAdoptionWindowTests.Pause_and_close_deadlines_in_the_window_are_info_and_the_others_stay_warnings`, który pada sporadycznie także na bazowym `93221f0` (1 z 6 uruchomień w osobnym worktree; DW-324). Nie dotyka go ten ticket i nie jest `ForegroundTextSinkNotepadTests`, więc zapisany jako znany błąd, nie bramka.
- `web`: `npm run contracts`, `npm run typecheck`, `npm test`: 2020 testów, exit 0.
- `check-smoke.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1` w Windows PowerShell 5.1 i pwsh 7: wszystkie exit 0; samotest wypisuje przypadki 12, 13 i 14.
- Audyt macierzy I/O: każdy z 12 wierszy ma test (`SmokeFlowTests.Resilience`, `SmokeModeTests`).
- Nie uruchomiono (etap E2E, osobna sesja): `tools/check-smoke.ps1 -Publish` na żywo (trzy żywe przypadki kodów, przebiegi grające na kopii profilu). Kod kroków żywych jest sprawdzony tylko parsowaniem i samotestem.

**Ryzyka.** (1) Kontrola kopiuje profil Netflixa użytkownika do `%TEMP%`; po twardym zabiciu skryptu kopia ciasteczek zostaje, dopóki ktoś nie usunie `ms-check-smoke-*`. (2) Żywe przypadki 12-14 i nowy przebieg w data root nie były jeszcze uruchomione: pierwszy żywy bieg może ujawnić błąd skryptu (np. tile bez ikon: `appIconMissing` jest dozwolonym warn). (3) Czy Netflix koduje pasy w obrazie, nadal niezmierzone (DW-121 zamknięty regułą „wysokość albo szerokość”).

### Dev 11.8 #2 (2026-11-26, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`)

Status: built. Wywołanie `11.8 full`, próba 2 etapu dev po nieudanym E2E (próba 1, `### Attempt 1`).

**Przyczyna próby 1.** Domyślny `-CdpPort 9243` kontroli leżał poza 9220-9239 (`ConfigValidation`, AD-11), więc każdy `--smoke` z configiem kontroli kończył się kodem 6 (`configInvalid`).

**Poprawka.**
- `tools/check-smoke.ps1`: domyślny `-CdpPort` to 9233, `ValidateRange(9220, 9238)`, więc `<CdpPort>+1` (przeglądarka przypadku 14) też leży w 9220-9239. Porty 9233 i 9234 nie występują w żadnym innym skrypcie `tools/` (zajęte są 9223, 9224, 9228, 9230, 9231, 9237-9239) ani w `apps.json` użytkownika (9223, 9224).
- Ta sama klasa błędu: nowa funkcja `Get-CheckConfigProblems` odtwarza reguły `ConfigValidation`, które mogą złamać kafelki kontroli (zakres portu, duplikaty `id` i portu, kebab-case `id` i `service`, `title`, `icon`, `host`, `app`). Kafelki budowane są jedną funkcją `New-CheckTiles`, a skrypt kończy jako could not run (kod 2, przed startem jakiegokolwiek procesu), gdy config kontroli nie przeszedłby walidacji. Inne wartości configu kontroli (`id` `netflix` i `moonlight-pc`, `service`, `icon`, `host`, `app`) są poprawne.
- `-SelfTest`: przypadki, że domyślny port i cały zakres `-CdpPort` wraz z `+1` mieszczą się w 9220-9239, że config kontroli na portach 9220, 9233 i 9238 przechodzi reguły, że port 9243 jest problemem, oraz że zdublowany `id` i port, zły `id`, `icon`, `title` i pusty `host` są problemami.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs`: test `The_smoke_check_script_keeps_its_ports_inside_the_range_of_ConfigValidation` czyta `check-smoke.ps1`, przypina kopię zakresu (`$cdpPortMin`, `$cdpPortMax`) i zakres oraz domyślną wartość `-CdpPort` do `ConfigValidation.CdpPortMin/Max` i waliduje prawdziwym `ConfigValidation` config na portach skrajnych i domyślnym. To powtarzalny test regresji dla błędu próby 1 (porty poza zakresem) bez żywego uruchomienia.

**Weryfikacja (na UM760).**
- `dotnet test`: 4706 testów, 4704 przechodzą, 1 pominięty (`Dw301_burst_measurement_opt_in`), 1 pada: znany sporadyczny `OrchestratorLoopAdoptionWindowTests.Pause_and_close_deadlines_in_the_window_are_info_and_the_others_stay_warnings` (DW-324; trzy powtórzenia samego testu: pass, fail, pass; gałąź go nie dotyka, nie bramkuje).
- `check-smoke.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1` w Windows PowerShell 5.1 i w pwsh 7: wszystkie exit 0.
- `web/` bez zmian w tej próbie, więc kontrole web pominięte.
- Nie uruchomiono (etap E2E, próba 2): żywy `tools/check-smoke.ps1 -Publish`; po poprawce kroki 2, 3 i 5 i przypadek 14 (porównanie list procesów po kodzie 14) są do ponownego sprawdzenia na żywo. Przypuszczenie z próby 1, że zmiana listy procesów w przypadku 14 była skutkiem kodu 6, nie jest potwierdzone.

**Przegląd (thorough, cztery soczewki, próba 2).** Wpisy w `## Review Triage Log` (część jako `carried` z pierwszego przeglądu): high 0, medium 0, low 12, false 8 (20 wierszy, 4 `carried`). Patche (2 grupy `low`, bez zmiany publicznej powierzchni): (1) `.DESCRIPTION` `check-smoke.ps1` mówił, że kroki 3-5 sprawdzają blokadę przed każdym przebiegiem, a krok 3 robi to raz; opis poprawiony; (2) przypadek 14 porównywał pełną listę pidów Edge (procesy potomne wstają po `Start-CheckBrowser`), co prawdopodobnie dało zmianę listy z próby 1 E2E; teraz sprawdza, że proces główny przeglądarki kontroli żyje. Odroczone: 0 nowych (wpis `deferred` o `-SelfTest` poza `merge_checks` zostaje z pierwszego przeglądu). Odrzucone: pozostałe, z powodami w `## Review Triage Log`. `followup_review_recommended: false`: patche tylko `low`.

**Weryfikacja po patchach (na UM760).** `check-smoke.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1` w 5.1 i pwsh 7: exit 0; `ConfigValidationTests`: 284 testy przechodzą. Po patchach zmienił się tylko `tools/check-smoke.ps1`, który czyta jedynie test `ConfigValidationTests`.

### Dev 11.8 #3 (2026-11-26, ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`)

Status: built. Wywołanie `11.8 full`, próba 3 etapu dev, po tym jak Build lead nie mógł scalić gałęzi (merge check `dotnet test` czerwony na HEAD `ef8d9a2`, zielony na `93221f0`).

**Przyczyna.** To nie jest wpływ kodu ticketu, tylko wyścig w teście `OrchestratorLoopAdoptionWindowTests.Pause_and_close_deadlines_in_the_window_are_info_and_the_others_stay_warnings` (DW-324). Adopcja okna sama otwiera opuszczenie z własnym timerem `pause` (DW-189), a `LaunchApp` je kończy. Helper `TimerId(dispatched, "pause")` brał ostatni timer `pause` zaraz po `Post(Home)`. Gdy pętla nie zdążyła obsłużyć `Home`, był to stary timer 2: `TimerElapsed(2)` nie robił nic, a prawdziwy `pause:3` nie dostawał nigdy terminu, więc test czekał 10 s na `pauseResolved`. Diagnostyka (tymczasowy zrzut komend w komunikacie) potwierdziła kolejność `ScheduleTimer:pause:2 ... SendPagePause, ScheduleTimer:pause:3` w każdej porażce. Pełny przebieg obciąża procesor równoległymi testami, więc wyścig przegrywał niemal zawsze; sama klasa padała w ok. 3 z 8 przebiegów także przed zmianami ticketu. Produkt jest poprawny.

**Poprawka.** `tests/MediaStation.Core.Tests/OrchestratorLoopAdoptionWindowTests.cs`: nowy helper `TimerIdAfter<TTrigger>` czeka na timer danego właściciela zaplanowany po ostatniej komendzie `TTrigger`; test pauzy używa `TimerIdAfter<SendPagePause>`. Bez zmian w `src/` i `tools/check-*`.

**Weryfikacja (na UM760).**
- Sama klasa: 15 z 15 przebiegów zielonych.
- Pełny `dotnet test tests/MediaStation.Core.Tests` po poprawce DW-324: 3 z 3 przebiegi zielone (4536 testów, 0 niepowodzeń).
- DW-324 zamknięty z przyczyną w `deferred-work.md`.
- Przegląd (thorough, cztery soczewki, przebieg follow-up, diff od `93221f0`): 19 wpisów w `## Review Triage Log`, high 0, medium 0, low 15, false 4 (12 wierszy `carried`). Patche (2 wpisy `low`): przetłumaczone na angielski dwa nowe komentarze w `SmokeFlow.cs` (`ResolutionEnough`, komentarz przy bramce `quality`) i dodany test hosta `Unknown_expected_version_is_posted_with_the_actual_one_and_no_mismatch`. Defer: wpis `-SelfTest` w `merge_checks` już jest w `deferred` (`carried`). `followup_review_recommended: false` (żaden patch `high`).
- Po patchach: pełny `dotnet test tests/MediaStation.Core.Tests`: 4537 testów, 0 niepowodzeń; `BrowserHostTests` 941 z 941. Kontrole web (`contracts`, `typecheck`, `test`: 2020 testów) i `tools/check-smoke.ps1 -SelfTest`, `check-checks-module.ps1`, `check-run-entries.ps1` w 5.1 i pwsh 7: exit 0 (przed patchami; patche nie dotykają `web/` ani `tools/`).
- E2E: nie trzeba powtarzać dla zachowania. Zmiana w `src/` to dwa komentarze w `SmokeFlow.cs` (żaden kod ani tekst logu), a `tools/check-*` bez zmian. Wynik E2E próby 2 (`pass` na `af5e2d6`) zostaje ważny; decyzja o powtórzeniu należy do Ticket leada.

## E2E checks

### Attempt 1

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`), sprawdzone 2026-11-25. HEAD: `df62064d94ad2c6ef5919542e094e25b00c5fe31`. Czas: 2026-11-25 23:13–23:14 (czas lokalny). Sesja E2E 11.8.

Polecenie: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` (exit: VERDICT FAIL, 72 problemów). Dowody: `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261125-231332` (`steps.jsonl`, `run-*.jsonl`); wyjście skryptu w `%TEMP%\e2e118\out.txt`. Skrypt nie dotknął profilu ani configu użytkownika: `<tmp>` (`ms-check-smoke-20261125-231332-20036`) po przebiegu nie istnieje, żaden proces `MediaStation` nie został, `git status` czysty.

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publikacja Release z HEAD, `contracts`, build web | krok `-Publish` | pass | wyjście skryptu, kopia do `<tmp>\app\current` |
| Krok 1: `--smoke " "` i `"a b"` | kod 2 | pass | `run-bad-space.jsonl`, `run-bad-inner-space.jsonl` |
| Krok 2: nieznana aplikacja i `moonlight-pc` | kod 8, `unknownApp` / `notWebApp` | fail | kod 6, `configInvalid` |
| Krok „error code 13 portInUse” | listener na `cdpPort`, `--smoke netflix` | fail | kod 6, brak `browserStartFailed` |
| Krok „error code 14 profileInUse” | Edge kontroli na profilu, `--smoke netflix` | fail | kod 6, brak `browserStartFailed`; dodatkowo lista procesów profilu zmieniła się |
| Krok „error code 12 cdpUnavailable” | `Local State` z wyłączonym CDP | fail | kod 6, brak `appLaunch` i `cdpUnavailable` |
| Krok 4: druga instancja (`instanceRejected`, kod 3) i `"a b"` (kod 2) | przy żywej instancji kontroli | pass | `run-bad-with-instance.jsonl`, `run-instance-held.jsonl` |
| Przebiegi grające 1 i 2 na kopii profilu | `--smoke netflix` x2 | fail | kod 6, `configInvalid`, 0 `appLaunch` |
| Higiena: hash `config\` użytkownika, log użytkownika, `<tmp>` usunięty | koniec skryptu | pass | żaden z tych punktów nie jest na liście problemów |
| Gałąź `browserVersionMismatch` i tytuł panoramiczny na żywo | — | not-applicable | nie występują na żywo (plan, `Verification`); pokrycie testami jednostkowymi `SmokeFlowTests.Resilience` |

**Fail (wszystkie kroki 2, 3 i 5 z jednej przyczyny).**
- Oczekiwano: `MediaStation.exe --smoke ...` w data root kontroli czyta config kontroli, a kody wyjścia to 8, 13, 14, 12 i 0.
- Zaobserwowano: każdy proces `--smoke` z configiem kontroli kończy się kodem 6 (`configInvalid`). Log: `configError {"file":"apps.json","path":"$.apps[0].cdpPort","reason":"port 9243 poza zakresem 9220–9239"}`, potem `smokeReport {"failure":"configInvalid","exitCode":6,"steps":[]}`.
- Przyczyna (pewna z logu): domyślne `-CdpPort 9243` w `tools/check-smoke.ps1` leży poza zakresem, który waliduje `ConfigValidation` (`CdpPortMin = 9220`, `CdpPortMax = 9239`, AD-11). Config kontroli jest odrzucany jeszcze przed startem przeglądarki, więc żaden z trzech żywych przypadków kodów ani przebieg grający nie dochodzi do kodu, który testuje ticket.
- Przyczyna (przypuszczenie): brak testu, który waliduje config kontroli przez `ConfigValidation`; `-SelfTest` nie startuje aplikacji. Zmiana domyślnego `-CdpPort` na wolny port z 9220–9239 spoza `apps.json` użytkownika (tam `Get-UserCdpPorts`) wymaga też, by `<CdpPort>+1` dla przypadku 14 (Edge kontroli, bez walidacji configu) był wolny; port +1 poza zakresem jest dla `Start-CheckBrowser` dopuszczalny, ale zakres 9220–9239 ma tylko 20 portów, więc trzeba wybrać parę wolną od portów użytkownika.
- Zmiana listy porównania procesów w przypadku 14 (`the processes on ... changed`) to prawdopodobnie skutek uboczny: kontrola zabiła Edge kontroli po kodzie 6, zanim porównała listy. Do potwierdzenia po poprawce.

Nie sprawdzone w tym przebiegu (przez przyczynę powyżej): trzy żywe kody 12/13/14 na prawdziwym `MediaStation.exe`, pełny przebieg grający, `maxHeight`/`maxWidth` i wersje przeglądarki w `steps.jsonl`.

E2E verdict: fail

### Attempt 2

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; polecenie z AGENTS.md, `COMPUTERNAME` `MEDIASTATION`). HEAD: `af5e2d6cb124d34964a79a9a0a9b3e4a6da68977`. Czas: 2026-11-26 00:29-00:30 czasu lokalnego (wyjście skryptu i `steps.jsonl` podają UTC: 23:29:06-23:30:30). Sesja E2E 11.8 #2.

Polecenie: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` (exit 0, `VERDICT PASS`). Dowody: `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261125-232906` (`steps.jsonl`, `run-*.jsonl`, `watching-1.png`, `watching-2.png`); wyjście skryptu w `%TEMP%\e2e118b\out.txt`. Data root kontroli: `<tmp>\data`, `-CdpPort` 9233. Po przebiegu `<tmp>` nie istnieje, żaden proces `MediaStation` nie został, `git status` czysty (przed zapisem tej sekcji).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publikacja Release z HEAD, `contracts`, build web | krok `-Publish` | pass | wyjście skryptu (w `contracts` są `browser-version-confirmed` i `page-action-answered`) |
| Krok 1: `--smoke " "` i `"a b"` | kod 2 | pass | `run-bad-space.jsonl`, `run-bad-inner-space.jsonl` |
| Krok 2: nieznana aplikacja, `moonlight-pc` | kod 8, `unknownApp` / `notWebApp` | pass | `steps.jsonl` (próba 1 miała tu kod 6) |
| Krok 3, kod 13 `portInUse` | listener na `cdpPort`, `--smoke netflix` | pass | kod 13, `errorCode portInUse`, jeden `smokeReport` (`run-code-13.jsonl`) |
| Krok 3, kod 14 `profileInUse` | Edge kontroli na profilu, `--smoke netflix` | pass | kod 14, `errorCode profileInUse`; sprawdzenie pid głównego Edge zaliczone (poprawka z dev #2 działa) |
| Krok 3, kod 12 `cdpUnavailable` | `Local State` z wyłączonym CDP | pass | kod 12, `errorCode cdpUnavailable`, `steps [window, stop]` (`run-code-12.jsonl`) |
| Krok 4: druga instancja (kod 3) i `"a b"` (kod 2) | przy żywej instancji kontroli | pass | `run-instance-held.jsonl`, `run-bad-with-instance.jsonl` |
| Przebiegi grające 1 i 2 na kopii profilu | `--smoke netflix` x2 | pass | kod 0; `maxHeight` 1080, `maxWidth` 1920, `keySystem` PlayReady 3000, `browserVersionExpected` = `browserVersionActual` = `158.0.4370.33`; kroki `play, quality, pause, back, stop`; bramka profilu: `shown` w 1, `skipped` w 2 |
| Higiena: hash `config\` użytkownika, log użytkownika, `<tmp>` usunięty | koniec skryptu | pass | żaden z tych punktów nie jest na liście problemów; `<tmp>` nie istnieje |
| Zrzut `watching-1.png` | obejrzany | uwaga | pokazuje czarny ekran z kołem ładowania (buforowanie), nie klatkę wideo; jakość dowodzi log (`maxHeight`/`maxWidth` z `pageMedia`), nie zrzut |
| Gałąź `browserVersionMismatch` i tytuł panoramiczny na żywo | - | not-applicable | nie występują na żywo (plan, `Verification`); pokrycie testami jednostkowymi `SmokeFlowTests.Resilience`; przebieg na żywo dał 1920x1080 |
| DW-162 (`CardOpenWait`) i DW-208 (budżet OK) na żywo | - | not-applicable | żaden przebieg nie wszedł w wolny modal; pokrycie testami jednostkowymi; do zbiorczego odbioru na UM760 |

E2E verdict: pass

### Attempt 3

Maszyna: UM760 (`MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; polecenie z AGENTS.md). HEAD: `798a54594d65105da4b575dbb2a713a50569a2f4` (po dev #3: test wyścigu DW-324, dwa komentarze po angielsku, jeden test hosta; bez zmiany zachowania). Czas: 2026-11-26 01:06-01:08 czasu lokalnego (wyjście skryptu podaje UTC: 00:07:02-00:08:14). Sesja E2E 11.8 #3.

Polecenie: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish` (`VERDICT PASS`). Kod wyjścia samego skryptu nie jest pewny: `$LASTEXITCODE` po potoku `Tee-Object` pokazał 0, a wiersz `VERDICT PASS` jest w wyjściu. Dowody: `%LOCALAPPDATA%\MediaStation\logs\smoke-evidence-20261126-000647` (`steps.jsonl`, `run-*.jsonl`, `watching-1.png`, `watching-2.png`); wyjście skryptu w `%TEMP%\e2e118c\out.txt`. Data root kontroli: `<tmp>\data`, `-CdpPort` 9233. Po przebiegu `<tmp>` nie istnieje, żaden proces `MediaStation` nie został, `git status` czysty (przed zapisem tej sekcji).

| Scenariusz | Polecenie / działanie | Wynik | Dowód |
|---|---|---|---|
| Publikacja Release z HEAD, `contracts`, build web | krok `-Publish` | pass | wyjście skryptu |
| Krok 1: `--smoke " "` i `"a b"` | kod 2 | pass | `run-bad-space.jsonl`, `run-bad-inner-space.jsonl` |
| Krok 2: nieznana aplikacja, `moonlight-pc` | kod 8 | pass | `run-unknown-app.jsonl`, `run-not-web.jsonl` |
| Krok 3, kod 13 `portInUse` | listener na `cdpPort` | pass | kod 13, `errorCode portInUse`, `steps [stop]` (`run-code-13.jsonl`) |
| Krok 3, kod 14 `profileInUse` | Edge kontroli na profilu | pass | kod 14, `errorCode profileInUse` (`run-code-14.jsonl`) |
| Krok 3, kod 12 `cdpUnavailable` | `Local State` z wyłączonym CDP | pass | kod 12, `errorCode cdpUnavailable`, `steps [window, stop]` (`run-code-12.jsonl`) |
| Krok 4: druga instancja (kod 3) i `"a b"` (kod 2) | przy żywej instancji | pass | `run-instance-held.jsonl`, `run-bad-with-instance.jsonl` |
| Przebiegi grające 1 i 2 na kopii profilu | `--smoke netflix` x2 | pass | kod 0; `maxHeight` 1080, `maxWidth` 1920, `keySystem` PlayReady 3000, `browserVersionExpected` = `browserVersionActual` = `158.0.4370.33`; kroki `play, quality, pause, back, stop`; bramka profilu: `shown` w 1, `skipped` w 2 (`run-live-1.jsonl`, `run-live-2.jsonl`) |
| Higiena: konfiguracja i log użytkownika, `<tmp>` | koniec skryptu | pass | brak na liście problemów; `<tmp>` nie istnieje |
| Gałąź `browserVersionMismatch` i tytuł panoramiczny na żywo | - | not-applicable | nie występują na żywo; pokrycie testami jednostkowymi `SmokeFlowTests.Resilience`; przebieg na żywo dał 1920x1080 |
| DW-162 (`CardOpenWait`) i DW-208 (budżet OK) na żywo | - | not-applicable | żaden przebieg nie wszedł w wolny modal; pokrycie testami jednostkowymi; do zbiorczego odbioru na UM760 |

Zrzuty `watching-*.png` nie były oglądane ponownie: jakość dowodzi log (`maxHeight`/`maxWidth`), jak w próbie 2.

E2E verdict: pass
