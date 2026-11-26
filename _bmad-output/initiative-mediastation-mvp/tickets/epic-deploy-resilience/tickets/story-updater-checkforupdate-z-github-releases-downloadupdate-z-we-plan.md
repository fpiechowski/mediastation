---
title: 'Updater: CheckForUpdate z GitHub Releases, DownloadUpdate z weryfikacją sha256 i pole update w snapshocie'
type: 'feature'
ticket: '13'
created: '2026-11-26'
status: 'done'
baseline_revision: '237364bb663b69f9a519edcf22a8ccca86ac7ff7'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter', 'edge-case-hunter', 'verification-gap', 'intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: ['oversized']
deferred:
  - summary: >-
      Suma `.sha256` z tego samego release'u nie chroni przed podmienionym release'em (brak podpisu paczki).
    evidence: |-
      Zip i `.sha256` pochodzą z tego samego release'u, więc kto zmieni zasoby, zmieni oba. Zapisane jako DW-329 (owner architecture).
    location: >-
      src/MediaStation.App/Update/Updater.cs (DownloadCoreAsync)
    severity: low
---

<intent-contract>

## Intent

**Problem:** Done when 7 epiki (AD-17) nie ma Updatera. Nic w `src/` nie pyta GitHub Releases, nie pobiera paczki i nie sprawdza `.sha256`. Snapshot nie ma pola `update`, a walidacja `update.repo` przyjmuje `owner/..` (F18). Wpis 14 (przycisk na Home, jedno OK, `ApplyUpdate`) potrzebuje tego wszystkiego.

**Approach:** Updater to wykonawca w App za nowym portem `IUpdaterPort`, z transportem HTTP za interfejsem `IUpdateTransport` (fake w testach). Czysta logika (odczyt JSON release'u, decyzja o ofercie, format `.sha256`, adres API) jest w Core. Orchestrator wysyła `CheckForUpdate` przy starcie i co 24 h, trzyma stan `update` w snapshocie i na Intent `InstallUpdate` wysyła `DownloadUpdate`. Kontrola `tools/check-update.ps1` sprawdza ścieżkę na żywo z wersji zainstalowanej z `-DataRoot` i z lokalnym serwerem HTTP zamiast GitHub.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona komendą z AGENTS.md 2026-11-26.
- Bramka: Updater działa tylko w trybie głównym (`StartRun`), gdy jest `install.json` (`_install` nie jest `null`), build nie ma `SHELL_DEV_SERVER` i `_install.CurrentVersion` przechodzi `VersionFolder.IsValidName`. Inaczej Orchestrator dostaje `updateChecks: false` (brak `CheckForUpdate` i timera), Updater nie powstaje, a App loguje raz `info updateChecksDisabled {reason: notInstalled|devServer|currentVersionInvalid}`. Decyzję podejmuje czysta funkcja w Core (`UpdateGate`), App podaje fakty.
- Własna wersja to `_install.CurrentVersion` (nazwa katalogu wersji), nie `AppVersion()` (w buildzie z `bin/` ma `+sha`, a `VersionOrder.Compare` wtedy rzuca).
- Adres API: `https://api.github.com/repos/<update.repo>/releases/latest`. Nadpisanie tylko dla kontroli: zmienna `MEDIASTATION_UPDATE_API` = origin `http://localhost:<port>`, `http://127.0.0.1:<port>` albo `http://[::1]:<port>` (bez ścieżki poza `/`, bez query, bez userinfo). Inna wartość wyłącza Updater (`warn updateChecksDisabled {reason: apiOverrideInvalid}`), żeby test nigdy po cichu nie trafił w GitHub. Użyte nadpisanie: wpis `info updateApiOverride {api}` przy starcie.
- Adresy assetów: bez nadpisania tylko `https://github.com/<owner>/<repo>/releases/download/…`; z nadpisaniem tylko ten sam origin. Inny adres to brak oferty (`assetUrlRejected`).
- Żądania: nagłówki `User-Agent: MediaStation/<wersja>`, `Accept: application/vnd.github+json`, `X-GitHub-Api-Version: 2022-11-28`, bez `Authorization` i bez tokenu. Limity: JSON 1 MiB, `.sha256` 4 KiB, zip 1 GiB; czas: sprawdzenie 30 s, pobranie 15 min. Przekroczenie to błąd tej operacji.
- Oferta (`UpdateOffer.Decide`): `tag_name` = `v` + nazwa wersji (`VersionFolder.IsValidName`), `draft` i `prerelease` `false`, wersja wyższa od własnej (`VersionOrder.Compare > 0`), nie na liście `rejected-versions.json`, są oba assety `MediaStation-<v>-win-x64.zip` i `MediaStation-<v>-win-x64.zip.sha256` z dozwolonym adresem. Nieczytelna lista odrzuconych to brak oferty (`rejectedUnreadable`) i `warn rejectedVersionsUnreadable`.
- `.sha256`: jedna linia `<64 hex>  <nazwa zipu>` (LF albo CRLF na końcu dozwolone, hex bez rozróżniania wielkości liter), nazwa = nazwa assetu zipu.
- Pliki: staging w `<data root>\staging\` (`DataPaths.Staging`), pliki pisane pod `.partial` i zmieniane po końcu. Rozpakowanie do `<install root>\.<v>.partial-<guid>` (`ZipFile.ExtractToDirectory`, chroni przed `..` w nazwach), sprawdzenie `MediaStation.exe` na szczycie, potem `Directory.Move` na `<install root>\<v>`. Po sukcesie zip i `.sha256` ze stagingu są usuwane. Po każdym błędzie nie zostaje ani katalog `.partial-*`, ani plik `.partial`.
- Istniejący `<install root>\<v>` (wcześniejsze pobranie bez zastosowania): najpierw `Directory.Move` na `.<v>.stale-<guid>`, potem nowy katalog na miejsce, potem usunięcie starego best-effort (`warn updateStaleDirLeft` przy błędzie). Błąd przeniesienia to `CommandFailed{UpdateDownloadFailed}` z `reason: versionDirBusy`. Nigdy nie rusza katalogu bieżącej wersji.
- `DownloadUpdate{version}` ponawia `GET releases/latest` i wymaga oferty dokładnie tej wersji; inaczej `UpdateDownloadFailed` z `reason: releaseChanged`.
- Zła suma: `CommandFailed{cmdId, UpdateChecksumMismatch}`, `warn updateChecksumMismatch {version, expected, actual}`, zip usunięty, brak rozpakowania i brak katalogu wersji.
- Wykonawca nie przepuszcza wyjątków przez port (AD-4); praca idzie poza wątek pętli (`Task.Run`, wzór `NativeAppHost.cs:89-101`), najwyżej jedna operacja naraz. `Check` w trakcie pobierania: `info updateCheckSkipped {reason: busy}`. `Dispose` anuluje operację w toku.
- Orchestrator: `CheckForUpdate` i timer dobowy z `cmdId` 0 i zarezerwowanym `timerId` -2 (wzór `StaleMuteCleanupPolicy`), więc numeracja komend istniejących testów się nie zmienia. `DownloadUpdate` dostaje `NextCmdId()`.
- Snapshot: `update` to ostatnie, wymagane pole `ShellSnapshot`; JSON `"update":{"available":false,"version":null,"phase":"idle"}`, `phase` to `idle|downloading|applying|failed`. Typy TS tylko z generatora.
- Teksty w kodzie, komentarzach, logach i `docs/` po angielsku; plan po polsku. `tools/*.ps1` działa w Windows PowerShell 5.1 i w pwsh 7.
- Wszystkie wpisy `hitl = false`.

**Never:**
- `ApplyUpdate` po `UpdateStaged`, przycisk w Shell i jego teksty (wpis 14).
- Odczyt albo zapis `config/` użytkownika, instalacja do `%LOCALAPPDATA%\Programs\MediaStation`, cudze zadania i procesy, start exe bez `install.json` na domyślnym data roocie w kontroli.
- Push, tagi, tworzenie albo usuwanie GitHub Release. Dozwolony jest tylko odczyt `GET` publicznego `releases/latest` repo `fpiechowski/mediastation`.
- Token GitHub, akcje na `api.github.com` inne niż `releases/latest`, nadpisanie API przez `settings.json`.
- Zmiana `architecture-mediastation.md` (czytają ją inne sesje).
- Nowy `ErrorCode` albo zmiana kolejności enumu.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Nowszy release | własna `0.0.0`, `tag_name` `v0.0.1`, oba assety | `UpdateAvailable{0.0.1}`, `info updateAvailable {version, current}` | — |
| Ten sam lub starszy | `v0.0.0` albo `v0.0.0-rc.1` | brak Eventu, `info updateCheckNoUpdate {reason: notNewer}` | — |
| Brak release'u | HTTP 404 | brak Eventu, `info updateCheckNoRelease` | — |
| Błąd sieci | wyjątek, czas, 5xx, 403 | brak Eventu, `warn updateCheckFailed {reason, status?}` | proces żyje |
| Odrzucona | wersja na `rejected-versions.json` | brak Eventu, `updateCheckNoUpdate {reason: rejected}` | — |
| Draft, prerelease, zły tag, brak assetu, obcy URL | flagi `true`, `vfoo`, brak `.sha256`, asset spoza dozwolonych | brak Eventu, `updateCheckNoUpdate {reason: draft|prerelease|badTag|noAssets|assetUrlRejected}` | — |
| Zły JSON | nie-JSON albo brak `tag_name` | brak Eventu, `warn updateCheckFailed {reason: invalidRelease}` | — |
| Dobra suma | zip zgodny z `.sha256` | `<install root>\<v>\MediaStation.exe`, `UpdateStaged{v, path}`, `info updateStaged` | — |
| Zła suma | hash różny | `CommandFailed{UpdateChecksumMismatch}`, brak `<v>\` i `.partial-*` | zip usunięty |
| Zły `.sha256` | dwie linie, zła nazwa, nie-hex | `CommandFailed{UpdateDownloadFailed}`, `reason: checksumFileInvalid` | jw. |
| Zip bez exe | brak `MediaStation.exe` na szczycie | `UpdateDownloadFailed`, `reason: badPackage` | `.partial-*` usunięty |
| Release zmienił się | przy pobraniu inna wersja | `UpdateDownloadFailed`, `reason: releaseChanged` | — |
| `update.repo` | `""`, `a b/c`, `a/b c`, `owner/..`, `owner/.`, `a/b..c`, `owner/` | błąd configu `$.update.repo` „nie jest w formacie owner/name” | ekran błędu configu |
| Bramka | bez `install.json`, `SHELL_DEV_SERVER`, zła nazwa katalogu, złe `MEDIASTATION_UPDATE_API` | brak żądań HTTP, `updateChecksDisabled {reason}` | — |
| Stan: dostępna | `UpdateAvailable{v}` w `idle`/`failed` z inną wersją | snapshot `{true, v, idle}` | ta sama wersja: bez snapshotu |
| Stan: `InstallUpdate` | `available` i `idle`/`failed` | `DownloadUpdate{cmdId, v}`, snapshot `downloading` | w innym stanie: bez komend, ślad `installUpdateIgnored` |
| Stan: wynik | `UpdateStaged{v}` w `downloading` / `CommandFailed` tego `cmdId` | snapshot `applying` / `failed` | inny `cmdId` albo wersja: bez zmiany |
| Stan: dobowy | `TimerElapsed(-2)` | nowy timer +24 h i `CheckForUpdate(0)`; w `downloading`/`applying` sam timer | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Config/ConfigValidation.cs:220,608` -- regex `GitHubRepo`; dodaj odrzucenie nazwy `.`, `..` i każdej z `..` (F18). `tests/MediaStation.Core.Tests/ConfigValidationTests.cs:1341` (`Update_repo_must_be_owner_slash_name`) -- dopisz przypadki z matrycy.
- `src/MediaStation.Core/Config/Settings.cs:40-48` -- `UpdateSettings.Repo` (domyślnie `fpiechowski/mediastation`); bez nowych pól, więc test schematu `ConfigValidationTests.cs:1541` zostaje.
- `src/MediaStation.Core/Contracts/Messages.cs` -- Eventy `UpdateAvailable(string Version)`, `UpdateStaged(string Version, string Path)` obok `ApplyVersionRequested` (l.69); Intent `InstallUpdate()` (bez pól) obok `LaunchApp`; `ErrorCode` bez zmian (`UpdateDownloadFailed` l.246, `UpdateChecksumMismatch` l.249). Doc `Command` (l.24): dopisz `CheckForUpdate` do fire-and-forget.
- `src/MediaStation.Core/Contracts/AppCommands.cs:165-172` -- `CheckForUpdate(long CmdId)` i `DownloadUpdate(long CmdId, string Version)` jako `UpdateCommand`.
- `src/MediaStation.Core/Contracts/MessageTypes.cs:14-72` -- zarejestruj 5 rekordów (schematy `check-for-update`, `download-update`, `update-available`, `update-staged`, `install-update`).
- `src/MediaStation.Core/Contracts/ShellSnapshot.cs:57-63` -- `UpdateSnapshot(bool Available, string? Version, UpdatePhase Phase)` ze stałą `UpdateSnapshot.None`, enum `UpdatePhase { Idle, Downloading, Applying, Failed }`, pole `Update` na końcu `ShellSnapshot`.
- `src/MediaStation.Core/Config/ShellSnapshotFactory.cs:19` i `src/MediaStation.Core/Orchestrator/Orchestrator.cs:295-313` (`Snapshot()`) -- jedyne miejsca budowy snapshotu w `src/`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:16-59,189` -- `OrchestratorResult` dostaje `UpdateTrace? Update` (ślad dla pętli); konstruktor dostaje ostatni parametr `bool updateChecks = false`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs` -- dziś tylko `OnApplyVersionRequested`; tu idą nowe ramiona. `Orchestrator.Startup.cs:19-38` (start, wzór jednorazowego timera `_staleMuteStartedAt`), `Orchestrator.Timers.cs:21-85` (pierwsze ramię: zarezerwowany id), `Orchestrator.Failures.cs:18-28` (`OnCommandFailed`), `StaleMuteCleanupPolicy.cs` (wzór stałej `TimerId`).
- `src/MediaStation.Core/Supervise/VersionOrder.cs`, `VersionFolder.cs`, `RejectedVersions.cs` -- tylko re-use (porównanie SemVer, nazwa wersji, `Parse`/`Contains`).
- `src/MediaStation.Core/Ports/Ports.cs:227-230` -- obok `IUpdatePort` nowy `IUpdaterPort { void Check(CheckForUpdate c); void Download(DownloadUpdate c); }`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs:43,68-181` -- nowy ostatni parametr `IUpdaterPort? updater = null` i dwa ramiona; bez portu zostaje `commandWithoutPort`. `OrchestratorLoop.cs:299-306,479-494` -- loguje `commandFailed` i ślady wyników (`intentIgnored` l.494 jako wzór wpisu ze śladu).
- `src/MediaStation.App/CompositionRoot.cs:91-100,310,355-356,435-452,703-708` -- `_install`, `supervisorPid`, tworzenie Orchestratora (`HostSelection.CreateOrchestrator(config, time, foregroundLookup)`), router z `ApplyUpdateExecutor` (wzór wpięcia), `AppVersion()`.
- `src/MediaStation.App/Hosts/HostSelection.cs:63` -- `CreateOrchestrator` dostaje `bool updateChecks = false`.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:65,82` -- przypina dokładny tekst wywołania `CreateOrchestrator`; zaktualizuj na nowy tekst.
- `src/MediaStation.App/Shell/ShellMessageGate.cs:21,69-71` -- lista Shell → Core; dopisz `installUpdate` (payload `{}`; AD-16: Intent dopisuje epika, która go wprowadza).
- `src/MediaStation.App/Shell/ShellBridge.cs:203-215` -- wpis `snapshotPublished` dostaje `update {available, version, phase}`.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:127-143` -- `RejectedVersionsFile(path).Read()` (re-use); `SupervisorRun.cs:400-428` -- wzór odczytu z `rejectedVersionsUnreadable`.
- `src/MediaStation.App/DataPaths.cs` -- `Staging`, `RejectedVersions`.
- `src/MediaStation.App/Supervise/ApplyUpdateExecutor.cs` (src `update`) -- wzór wykonawcy i logu; `tests/MediaStation.App.Tests/ApplyUpdateExecutorTests.cs` -- wzór testu z katalogiem tymczasowym; nowe pliki App linkuj w `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` (`<Compile Include=… Link=…>`).
- `src/MediaStation.App/Hosts/Browser/CdpSession.cs:328` -- jedyny `HttpClient` w App (wzór obsługi wyjątków). `src/MediaStation.Core/BannedSymbols.txt` banuje `System.Net`, pliki i `ZipFile` w Core: HTTP i pliki tylko w App.
- `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs:498-530,654,760,1157,1356-1421`, `ShellSnapshotContractTests.cs:9-23,31,42,67,114,123,163-182,199`, `ShellBridgeTests.cs:126`, `OrchestratorTestSupport.cs`, `OrchestratorStaleMuteTests.cs` (wzór timera z zarezerwowanym id), `CommandRouterTests.cs:491-553` -- testy do uzupełnienia.
- `web/shell/src/bridge.ts:63-75` (`isSnapshot`) -- dopisz sprawdzenie `update`; `web/shell/src/focus.test.ts:31-38`, `Placeholder.test.tsx:58-81`, `bridge.test.ts:47-92` -- obiekty snapshotu bez `update`.
- `tools/check-shell-long-title.ps1:158-164` -- buduje JSON snapshotu dla fałszywego mostu; dopisz `update`.
- `tools/check-supervise.ps1`, `tools/check-install.ps1` -- szkielet nowej kontroli (preflight, `package.ps1` dwa razy, `install.ps1 -DataRoot`, `Write-CheckConfig`, `Start-Process` z env jak przebieg X l.2504, `finally` z asercjami izolacji). `tools/check-audio-tiles.ps1:805-816` (`Write-RunConfig`) -- wzór zmiany `settings.json` kontroli. `tools/check-shell-long-title.ps1:115,211-239` -- `Get-FreePort` i `HttpListener` na `http://localhost:<port>/` w osobnym runspace. `tools/check-netflix-pause.ps1:1140,1297-1350,1844` -- CDP do WebView2 shella przez `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` (`Invoke-Cdp`, `Invoke-PageEvaluate`).
- `tools/MediaStation.Checks.psm1` -- tylko re-use (`Get-PreflightReason`, `Get-FolderHash`, `Invoke-ToolScript`, `Stop-ProcessesUnder`, `Write-CheckConfig`, `Get-RunEntries`, `Wait-For`, `Get-UserLogStartProblems`, `Get-StartPids`, `Wait-ForegroundLock`). Nie zmieniaj modułu; nie definiuj funkcji o nazwach z listy `$moved` w `tools/check-checks-module.ps1:91`.
- `docs/release.md` -- dopisz sekcję Updatera.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- ostatni numer DW-328.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Config/ConfigValidation.cs`, `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` -- F18: nazwa repo nie może być `.`, `..` ani zawierać `..`; przypadki z wiersza `update.repo` matrycy -- zanim Updater zbuduje URL.
- [x] `src/MediaStation.Core/Contracts/` (`Messages.cs`, `AppCommands.cs`, `MessageTypes.cs`, `ShellSnapshot.cs`), `src/MediaStation.Core/Config/ShellSnapshotFactory.cs` -- rekordy i pole `update` jak w Code Map -- kontrakty AD-16.
- [x] `tests/MediaStation.Core.Tests/CoreMessageContractTests.cs`, `ShellSnapshotContractTests.cs`, `ShellBridgeTests.cs` (wszystkie w `tests/MediaStation.Core.Tests/`) -- listy nazw i schematów, wiersze `title`/`required` dla 5 schematów, round-trip w stylu `applyUpdate`, JSON snapshotu z `update` na końcu, lista `required` z `update` -- strażnicy kontraktu.
- [x] `src/MediaStation.Core/Update/` (nowe): `UpdateGate` (fakty → `null` albo powód), `UpdateEndpoint` (repo + wartość zmiennej → adres `releases/latest` i reguła adresów assetów, albo powód `apiOverrideInvalid`), `GitHubRelease.Parse` (JSON → tag, `draft`, `prerelease`, assety `{name, url}`), `UpdateOffer.Decide` (wersja, release, lista odrzuconych albo `null` przy nieczytelnej, reguła adresów → oferta `{version, zipUrl, shaUrl, zipName}` albo powód), `Sha256File.Parse(text, zipName)` -- czysta logika bez I/O (AD-3).
- [x] `tests/MediaStation.Core.Tests/Update*Tests.cs` (nowe) -- każdy wiersz matrycy z decyzją, formatem `.sha256` i adresem, w tym nadpisania `http://localhost:1/`, `http://127.0.0.1:5/`, `http://[::1]:5` (dobre) i `https://evil.example`, `http://localhost:5/x`, `http://u@localhost:5`, `ftp://localhost` (złe).
- [x] `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, `Orchestrator.Update.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Timers.cs`, `Orchestrator.Failures.cs` -- stan `update` i ramiona z wierszy „Stan” matrycy; `UpdateTrace(string Msg, UpdatePhase From, UpdateSnapshot To, string Cause, string? Detail)` w `OrchestratorResult`; start z `updateChecks` wysyła raz na proces `CheckForUpdate(0)` i `ScheduleTimer(0, -2, "updateCheck", now + 24 h)` po istniejących komendach startu.
- [x] `tests/MediaStation.Core.Tests/OrchestratorUpdateTests.cs` (nowy) -- przejścia `idle → downloading → applying`, `downloading → failed → downloading`, zignorowane `InstallUpdate`, obcy `cmdId`, timer dobowy z `FakeTimeProvider`, `updateChecks: false` daje dokładnie dzisiejszą listę startu (bez `CheckForUpdate` i timera), snapshot niesie `update` w każdym przejściu.
- [x] `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs` -- ślad `UpdateTrace` jako wpis `info` o nazwie z `Msg`: `updateState {from, to: {available, version, phase}, cause, detail}` przy zmianie stanu albo `installUpdateIgnored {phase, available}` przy zignorowanym Intencie -- log przejść dla kontroli.
- [x] `src/MediaStation.Core/Ports/Ports.cs`, `src/MediaStation.App/Orchestrator/CommandRouter.cs`, `tests/MediaStation.Core.Tests/CommandRouterTests.cs` -- port `IUpdaterPort` i ramiona z testem fake'a.
- [x] `src/MediaStation.App/Update/IUpdateTransport.cs`, `HttpUpdateTransport.cs` (nowe) -- `GetTextAsync(uri, maxBytes, ct)` → `{status, text}` albo błąd z powodem, `DownloadToFileAsync(uri, path, maxBytes, ct)`; jeden `HttpClient` z `SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 }` (domyślny proxy systemu; loopback go omija), nagłówki z Boundaries -- HTTP za portem.
- [x] `src/MediaStation.App/Update/Updater.cs` (nowy, `IUpdaterPort`, `IDisposable`, src `update`) -- sprawdzenie i pobranie wg Boundaries i matrycy, wpisy logu z matrycy plus `info updateCheck {api, current}` na początku i `info updateDownload {version}`.
- [x] `tests/MediaStation.App.Tests/UpdaterTests.cs` (nowy) + link plików w `MediaStation.App.Tests.csproj` -- fake transport i katalogi tymczasowe: każdy wiersz matrycy Updatera, brak `<v>\` i `.partial-*` po złej sumie i po `badPackage`, zastąpienie istniejącego `<v>\`, `releaseChanged`, `busy`, `Dispose` w trakcie pobierania, brak wyjątku przez port.
- [x] `src/MediaStation.App/CompositionRoot.cs`, `src/MediaStation.App/Hosts/HostSelection.cs`, `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- bramka `UpdateGate` w `StartRun`, `Updater` w `CommandRouter` i w teardown, `CreateOrchestrator(config, time, foregroundLookup, updateChecks)`; test przypina nowy tekst wywołania.
- [x] `src/MediaStation.App/Shell/ShellMessageGate.cs`, `ShellBridge.cs`, `tests/MediaStation.Core.Tests/ShellMessageGateTests.cs`, `ShellBridgeTests.cs` -- `installUpdate` na liście Shell → Core; `update` we wpisie `snapshotPublished`.
- [x] `web/shell/src/bridge.ts`, `bridge.test.ts`, `focus.test.ts`, `Placeholder.test.tsx`, `tools/check-shell-long-title.ps1` -- `isSnapshot` wymaga `update` (`available` bool, `version` string albo `null`, `phase` z 4 wartości); obiekty snapshotu z `update`; test: snapshot bez `update` jest odrzucony.
- [x] `tools/check-update.ps1` (nowy) + `tools/fixtures/check-update.fixture.jsonl` -- kontrola z Design Notes; `-SelfTest` na fixture i na danych syntetycznych serwera (bez aplikacji); kody 0 PASS, 1 FAIL, 2 could not run.
- [x] `docs/release.md` -- sekcja „Updater” po angielsku: `update.repo`, `releases/latest` bez tokenu, kiedy nie sprawdza (bramka), staging i katalog wersji, `.sha256`, `MEDIASTATION_UPDATE_API` tylko dla kontroli (loopback), `tools/check-update.ps1`.
- [x] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-329 (`owner: architecture`): `.sha256` z tego samego release'u chroni przed uszkodzeniem, nie przed podmienionym release'em (brak podpisu); DW-330 (`owner: epic-deploy-resilience`): Updater nie cofa oferty, gdy `releases/latest` znów zwraca starszą wersję (Event tylko `UpdateAvailable` albo nic, AD-17).

**Acceptance Criteria:**
- Given wersja N zainstalowana z `-DataRoot` i serwer kontroli z N+1, when startuje `MediaStation.exe` z `MEDIASTATION_UPDATE_API` i Shell wysyła `installUpdate`, then log kontroli ma `updateAvailable {version: N+1}`, `snapshotPublished` z `update` w fazach `idle`, `downloading`, `applying`, a `<install root>\<N+1>\MediaStation.exe` ma `ProductVersion` N+1.
- Given ten sam przebieg z `.sha256` o złym hashu, when Shell wysyła `installUpdate`, then log ma `updateChecksumMismatch` i `commandFailed {errorCode: updateChecksumMismatch}`, snapshot ma `phase: failed`, a w katalogu instalacji nie ma `<N+1>\` ani `.partial-*`.
- Given dowolny przebieg kontroli, when kontrola się kończy, then `config/` użytkownika ma ten sam hash, log użytkownika nie ma wpisu `start` z pidami kontroli, `%LOCALAPPDATA%\Programs\MediaStation` nie powstał, a serwer nie dostał nagłówka `Authorization`.

## Implementation Notes

Dev 11.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26. Zrobione wg planu, bez odstępstw od `<intent-contract>`. Decyzje i niespodzianki:

- **Core, czysta logika** (`src/MediaStation.Core/Update/`): `UpdateGate`, `UpdateEndpoint`, `GitHubRelease`, `UpdateOffer`, `Sha256File`. `ConfigValidation.IsGitHubRepo` jest teraz publiczne (ta sama reguła co walidacja configu), a regex `GitHubRepo` odrzuca nazwę `.`, `..` i każdą z `..` (F18). `UpdateEndpoint` wymaga portu w nadpisaniu (`^http://(localhost|127.0.0.1|[::1]):<port>/?\z`), więc `http://localhost` bez portu też wyłącza Updater.
- **Adresy assetów** porównuje `Uri.AbsoluteUri` (po normalizacji `..`) z prefiksem bez rozróżniania wielkości liter, bo GitHub zapisuje repo we własnej wielkości liter.
- **Orchestrator**: stan `_update`, ramiona `UpdateAvailable`, `InstallUpdate`, `UpdateStaged`, `CommandFailed` (tylko `cmdId` trwającego pobrania), `TimerElapsed(-2)`. `UpdateCheckPolicy` (stała `TimerId = -2`, 24 h) leży obok w `Orchestrator.Update.cs`. `UpdateTrace.From` to sama faza (zgodnie z planem), więc wpis `updateState` ma `from` jako string fazy, a `to` jako `{available, version, phase}`.
- **Updater** (`src/MediaStation.App/Update/Updater.cs`): jeden `_busy` (Interlocked); `Check` w trakcie operacji to `updateCheckSkipped {reason: busy}`, a `Download` w trakcie operacji to `CommandFailed{UpdateDownloadFailed}` z `reason: busy`. Suma `.sha256` jest pobierana przed zipem (zły plik zatrzymuje przed dużym pobraniem). Pliki idą przez `.partial`; po sukcesie i po każdym błędzie zip i `.sha256` w stagingu są usuwane (powtórka pobiera je od nowa). `ZipFile.ExtractToDirectory` nie da się anulować, więc `Dispose` czeka do 5 s na koniec operacji. Zip nie ma limitu rozmiaru po rozpakowaniu (tylko 1 GiB paczki), zob. ryzyka.
- **Transport**: `HttpUpdateTransport` zwraca status, a nie rzuca dla non-2xx; pętla przekierowań kończy się ostatnim 302 (SocketsHttpHandler oddaje odpowiedź po 5 przekierowaniach), czyli `httpStatus 302` w logu.
- **Log**: wpis `snapshotPublished` ma `update {available, version, phase}` (faza camelCase), a pętla loguje `updateState` i `installUpdateIgnored` ze śladu `OrchestratorResult.Update`. `commandFailed` loguje `errorCode` jak dotąd (camelCase przez konwerter enumów logu).
- **Wpięcie**: `UpdaterSetup.Resolve` (App) robi bramkę i adres razem z jednym wpisem `updateChecksDisabled`/`updateApiOverride`; `CompositionRoot` buduje `Updater` po pętli i przed routerem, a `app.Exit` go zwalnia. `ShellOrigin.IsDevServer` to nowa stała z `#if SHELL_DEV_SERVER`.
- **Web**: `isSnapshot` wymaga `update`; testy `bridge`, `focus`, `Placeholder` mają `update`. `npm run contracts` generuje typy (w `web/contracts/generated`, poza repo).
- **Kontrola** `tools/check-update.ps1` + `tools/fixtures/check-update.fixture.jsonl`: `-SelfTest` (45 przypadków) przechodzi w PS 5.1 i pwsh 7; przebiegu na żywo ten etap nie robił (to etap E2E). Plik jest ASCII.
- **Pułapka CRLF**: katalog roboczy ma CRLF (autocrlf), a testy źródłowe (`OskWindowSourceTests`) czytają `CompositionRoot.cs` z `Environment.NewLine`; pliki zapisane z LF psują taki test, więc wszystkie zmienione i nowe pliki mają CRLF w drzewie roboczym.
- **Testy**: `UpdateLogicTests`, `OrchestratorUpdateTests`, router (2), kontrakty (`CoreMessageContractTests`, `ShellSnapshotContractTests`), `ShellBridgeTests` (3), `ShellMessageGateTests`, `CompositionRootStartupOrderTests` (wpięcie), `UpdaterTests` (47 z transportem i setupem), `HttpUpdateTransportTests` (lokalny `HttpListener`), `UpdaterSetupTests`.


## Plan Change Log

## Review Triage Log

### 2026-11-26 — Review pass
- verdicts: 56 findings — high 0, medium 1, low 41, false 14, maybe-false 0
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment. Pierwszy przebieg Blind Huntera i Intent Auditora dostał diff bez plików śledzonych (błąd w poleceniu `git diff`, specyfikacja ścieżek); diff zapisano od nowa i oba przeszły drugi raz. Wiersze B1 i I1 to pierwszy przebieg, B2 i I2 drugi.
- findings:
    - `[low]` `[patch]` B1.1 `HttpUpdateTransport.DownloadToFileAsync` łapie tylko `HttpRequestException`, więc zerwane połączenie w treści (`IOException`) idzie jako `fileError` — `CopyLimitedAsync` zamienia teraz `IOException` odczytu na `network` (zapis na dysk zostaje `IOException`); testy: port zamknięty i zerwana treść dla tekstu i pliku
    - `[low]` `[reject]` B1.2 `End()` po `_post` w `finally`: szybki ponowny `Download` dostałby `busy` — okno to mikrosekundy, a następny `InstallUpdate` czeka na snapshot i człowieka; poprawka wymaga przebudowy kolejności wyników
    - `[low]` `[patch]` B1.3 powód z `UpdateOffer.Decide` ginie w `releaseChanged` — wpis `updateDownloadFailed` ma teraz `cause` (`draft`, `rejected`, `rejectedUnreadable`, `otherVersion`...), testy `otherVersion` i `rejected`
    - `[low]` `[reject]` B1.4 brak limitu rozpakowanego rozmiaru, kontroli miejsca, nieprzerywalny `ExtractToDirectory`, `Dispose` 5 s, `_running` bez `Volatile` — paczkę buduje i publikuje właściciel repo, okno jest na końcu procesu, a poprawka dokłada strażniki i blokady
    - `[low]` `[defer]` B1.5 `.sha256` z tego samego release'u chroni przed uszkodzeniem, nie przed podmianą; `MEDIASTATION_UPDATE_API` działa w każdym zainstalowanym buildzie — brak podpisu to już DW-329 (owner architecture); nadpisanie jest tylko na loopback, więc kto ustawia zmienną procesu, i tak wykonuje kod
    - `[low]` `[patch]` B1.6 redirect nie jest sprawdzany względem listy hostów — GitHub sam przekierowuje na swój magazyn, `https`→`http` jest odrzucane przez handler; poprawka to dokładny opis w `docs/release.md` (a nie lista hostów)
    - `[false]` `[reject]` B1.7 stały limit 15 min, limit 60 żądań/h, brak `ETag` — czas pobrania podaje plan; żądania to sprawdzenie raz na dobę i jedno pobranie, a 403/429 trafia do logu jako `httpStatus`; żadne złe zachowanie nie występuje
    - `[low]` `[patch]` B1.8 `IsOverride` wyprowadzone z prefiksu `https://github.com/` — jawna flaga w rekordzie; testy dla `%2e%2e`, `..\..\`, innego portu, `:443` i `?query`; różnica wielkości liter w prefiksie jest nieszkodliwa (GitHub odrzuci inną ścieżkę)
    - `[false]` `[reject]` B1.9 `Sha256File` przyjmuje tylko dwie spacje — format zapisuje `package.ps1` (11.10: ASCII, LF, bez BOM), a przebieg A kontroli na żywo czyta prawdziwy plik
    - `[low]` `[patch]` B1.10 krok „S requests" kontroli przechodził przy `Count -ge 4` — wymaga teraz co najmniej 6 żądań `releases/latest` (A 2, B 2, C 1, R 1) i po 2 odpowiedzi dla `.sha256` i zipa (A, B)
    - `[low]` `[patch]` B1.11 ponowna próba wysłania `installUpdate` przez CDP mogła wysłać Intent dwa razy (i dać fałszywe `installUpdateIgnored`) — kontrola czeka teraz na stronę shella (`Get-ShellPage`) i wysyła raz; usunięto nieużywane `$script:lastCdpError`; porównania bajtów exe i długości snu pominięte (ProductVersion wystarcza, sny nie osłabiają asercji)
    - `[low]` `[patch]` B1.12 higiena testów — usunięte nieużywane `_requests` i `_handler`; dodane testy Orchestratora: oferta w `applying` bez zmiany i timer dobowy w `applying`; wyścig portu i czasy testów zostają (wzór reszty testów)
    - `[low]` `[patch]` B1.13 `TryBegin` odmawia też po `Dispose` i komentarz „after a failure" w `finally` był nieścisły — komentarze poprawione
    - `[low]` `[patch]` E1 zerwany strumień w `DownloadToFileAsync` to `fileError` zamiast `network` — jak B1.1
    - `[low]` `[reject]` E2 `Task.Run` rzucający w `Start` przy `Download` nie wysyła `CommandFailed` — `Task.Run` rzuca tylko przy braku pamięci i podobnych awariach procesu
    - `[low]` `[reject]` E3 `Download` w trakcie sprawdzenia dostaje `busy` i faza idzie w `failed` — okno to sprawdzenie na starcie albo raz na dobę (zwykle setki ms), a użytkownik ponawia; poprawka to kolejkowanie operacji, więcej niż prosta poprawka
    - `[low]` `[reject]` E4 `Dispose` między `TryBegin` a `Start` — wyścig tylko przy zamykaniu, proces i tak kończy; poprawka wymaga wspólnej blokady
    - `[low]` `[reject]` E5 `Dispose` czeka 5 s, a `ExtractToDirectory` trwa, potem `_disposed.Dispose()` — jak B1.4, tylko przy zamykaniu
    - `[low]` `[patch]` E6 `Download` anulowany przez `Dispose` w pobraniu release'u logował ostrzeżenie i wysyłał `CommandFailed` po zamknięciu — teraz wraca bez wyniku; test `Dispose_during_the_release_fetch...`
    - `[low]` `[patch]` E7 powód `Decide` ginie w `releaseChanged` — jak B1.3
    - `[low]` `[patch]` E8 nadpisanie `http://localhost:80` albo `:05001` psuło prefiks assetów (`Uri.AbsoluteUri` zapisuje inaczej) — origin jest teraz zapisany tak jak zapisuje go `Uri` (`GetLeftPart`), port > 65535 daje `apiOverrideInvalid`; testy
    - `[low]` `[reject]` E9 wersje różniące się tylko wielkością liter (`1.0.0-RC.1` i `1.0.0-rc.1`) — wymaga dwóch wydań o takich nazwach; poprawka zmienia regułę `VersionOrder` z 11.12
    - `[low]` `[patch]` E10 `NotSupportedException` i `ArgumentException` z `ExtractToDirectory` szły jako `unexpected` — mapowane na `badPackage` (ten sam `CommandFailed` jak dotąd, zmienia się tylko powód w logu)
    - `[low]` `[patch]` E11 kat. `.partial-*` i `.stale-*` po zabitym procesie zostają w katalogu instalacji na stałe — `SweepLeftovers` usuwa je przed kolejnym pobraniem (nazwa dokładnie `.<wersja>.(partial|stale)-<32 hex>`); test z folderami, które mają zostać
    - `[false]` `[reject]` E12 BOM w odpowiedzi serwera psuje `JsonDocument.Parse` — API GitHub nie wysyła BOM, a serwer kontroli zapisuje bez BOM
    - `[low]` `[reject]` E13 pobranie assetu wysyła `Accept: application/octet-stream`, nie `vnd.github+json` — odstępstwo od zdania w planie jest celowe (adres `browser_download_url` to zwykłe pobranie, nie API), nic nie zależy od tego nagłówka
    - `[false]` `[reject]` E14 `_post` rzucający w `Fail` gubi wynik — `OrchestratorLoop.Post` po `Dispose` jest no-opem (sprawdzone w kodzie), a `Updater` jest zwalniany w `app.Exit` przed `TeardownSequence`
    - `[low]` `[reject]` E15 strażnik „nigdy nie rusza bieżącej wersji" porównuje porządkowo — jak E9
    - `[low]` `[patch]` G1 żaden test nie sprawdza limitów przekazywanych transportowi (`ChecksumFileLimit`, `PackageLimit`, `ReleaseJsonLimit`) — kod jest poprawny, więc luka jest tylko w teście, a przebieg A kontroli na żywo wykryłby zamianę; `FakeTransport` zapisuje teraz `(nazwa, limit)` i test dobrego pobrania je sprawdza
    - `[low]` `[patch]` G2 `OrchestratorLoop.LogUpdate` bez testu, kształt wpisu sprawdzała tylko kontrola na żywo — test `The_loop_logs_the_update_transitions...` (`updateState` z `from`, `to`, `cause`, `detail` i `installUpdateIgnored` z `phase`, `available`)
    - `[low]` `[patch]` G3 mapowanie błędu sieci w `DownloadToFileAsync` bez testu — jak B1.1 (test portu zamkniętego dla pobrania)
    - `[low]` `[patch]` G4 `LogUpdate` i `PhaseName` stały między komentarzem a `LogOsk` — przeniesione, własny komentarz
    - `[false]` `[reject]` G5 test wpięcia w `CompositionRoot` sprawdza tekst źródła — taka jest konwencja projektu dla `CompositionRoot` (nie da się go wykonać w teście), a ścieżkę routera i `Dispose` obejmuje przebieg na żywo
    - `[false]` `[reject]` I1 audytor pierwszego przebiegu nie widział plików śledzonych (błąd specyfikacji ścieżek w poleceniu diff) i opisał rozbieżności „brak Orchestratora, kontraktów, walidacji, wpięcia" — diff został zapisany od nowa z plikami śledzonymi i audytor przebiegł drugi raz (wiersze I2)
    - `[low]` `[patch]` B2.1 komentarz `LogOsk` opisywał `LogUpdate` — jak G4
    - `[low]` `[patch]` B2.2 zdanie w dokumencie `Command` (`Messages.cs`) bez przecinka po `SendPageOsk` — zdanie poprawione
    - `[low]` `[reject]` B2.3 `Download` w trakcie sprawdzenia daje `busy` i fazę `failed` — jak E3
    - `[low]` `[patch]` B2.4 powód `Decide` ginie przy pobraniu — jak B1.3
    - `[low]` `[patch]` B2.5 redirect poza listą hostów, dokument obiecuje za dużo — jak B1.6
    - `[low]` `[patch]` B2.6 `IOException` w `DownloadToFileAsync` — jak B1.1
    - `[low]` `[patch]` B2.7 zamknięcie aplikacji w trakcie rozpakowania i pozostałe foldery — pozostałe foldery: jak E11; blokowanie `Dispose` do 5 s i brak anulowania rozpakowania: jak B1.4 (odrzucone)
    - `[low]` `[reject]` B2.8 brak kontroli wolnego miejsca i rozmiaru po rozpakowaniu — jak B1.4
    - `[low]` `[reject]` B2.9 trzy kopie `CamelCase.ConvertName` i `static _ => "-"` w bramce — kosmetyka bez nazwanej szkody; wspólny pomocnik dodałby publiczną powierzchnię
    - `[medium]` `[patch]` B2.10 `bridge.ts` trzymał ręczną listę faz `UPDATE_PHASES`: nowa faza w C# po cichu odrzucałaby każdy snapshot (Shell przestaje się odświeżać); lista jest teraz rekordem po kluczach typu `UpdatePhase` z generated (jak `ACTION_KINDS`), więc rozjazd nie przejdzie typechecku; test schematu sprawdza `update` i kolejność enumu
    - `[low]` `[reject]` B2.11 `applying` i `failed` bez wyjścia do czasu wpisu 11.14 — wyjście z `failed` to ponowny `InstallUpdate` (jest), a `applying` kończy `ApplyUpdate` z wpisu 11.14 (plan, Design Notes); idzie do `Open` w handoffie
    - `[low]` `[patch]` B2.12 nadpisanie `:80` i jawna flaga `IsOverride` — jak E8 i B1.8
    - `[low]` `[reject]` B2.13 testy wpięcia trzymają się brzmienia kodu — jak G5 (konwencja projektu)
    - `[low]` `[patch]` B2.14 luki w `docs/release.md` — dopisane limity i czasy, lista odrzuconych nieczytelna, wpisy logu (`updateCheckSkipped`, `updateDownloadFailed` z `cause`), oferta wisi do restartu (DW-330), sprzątanie po awarii
    - `[false]` `[reject]` I2.1 żywą ścieżkę z prawdziwym exe sprawdza `tools/check-update.ps1`, nie `dotnet test` — tak mówi `verify`; przebieg robi etap E2E
    - `[false]` `[reject]` I2.2 `DownloadUpdate` w żywym przebiegu idzie przez Intent `installUpdate` z shella — decyzja planu 2026-11-26 (auto) (Design Notes), przycisk to wpis 11.14
    - `[false]` `[reject]` I2.3 `update.repo` zostaje `owner/name`, a zmienna `MEDIASTATION_UPDATE_API` zmienia tylko origin API — decyzja planu 2026-11-26 (auto), zgodna z walidacją F18
    - `[false]` `[reject]` I2.4 „Debug nie sprawdza" jako stała `ShellOrigin.IsDevServer` (`#if SHELL_DEV_SERVER`) — w buildzie Debug ustawia ją właściwość `MediaStationShellFromDevServer`; bramka ma test jednostkowy z `devServer: true`
    - `[false]` `[reject]` I2.5 zachowania ponad tekst wpisu (draft, prerelease, lista adresów assetów, ponowne pobranie release'u, limity) — wymaga ich plan (Boundaries), nie jest to odstępstwo
    - `[false]` `[reject]` I2.6 luki zapisane w diffie (DW-329, DW-330, `applying` do 11.14) — to zapisane decyzje planu, nie rozbieżność z intencją
    - `[false]` `[reject]` I2.7 prawdziwe GitHub API tylko jako opcjonalny przebieg G — `verify` mówi „best-effort"
    - `[false]` `[reject]` I2.8 wygenerowane typy TS i schematy nie są w diffie — pliki są poza repo (`web/contracts/generated`), a `npm run contracts` i `typecheck` przeszły

### 2026-11-26 — Review pass (Dev 11.13 #2, przebieg uzupełniający po poprawce kontroli)
- verdicts: 30 findings — high 0, medium 0, low 23, false 7, maybe-false 0
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment, na diffie od `baseline_revision` (cały wpis, nie tylko przebieg #2). Zmiana przebiegu #2 to wyłącznie `tools/check-update.ps1`; kod produktu bez zmian od pierwszego przeglądu, więc wiersze o tym samym miejscu i twierdzeniu są `carried` z pierwszego przeglądu. Wiersze BH, E, V i IA to kolejno Blind Hunter, Edge Case Hunter, Verification Gap i Intent Alignment.
- findings:
    - `[low]` `[reject]` BH1 `ExtractToDirectory` bez limitu rozmiaru, czasu i anulowania — carried B1.4 (odrzucone: paczkę buduje i publikuje właściciel repo)
    - `[low]` `[reject]` BH2 `Dispose` blokuje do 5 s, potem zwalnia token, `_running` bez bariery — carried E4 i E5 (wyścig tylko przy zamykaniu aplikacji)
    - `[low]` `[reject]` BH3 nieudane sprawdzenie na starcie (sieć jeszcze nie działa) czeka 24 h na następne — kontrola na starcie i raz na dobę to wymóg wpisu (`CheckForUpdate` przy starcie i raz na dobę); krótszy ponowny strzał to nowa reguła z planowaniem ponowień, więcej niż prosta poprawka, a oferta nie jest krytyczna dla działania aplikacji
    - `[low]` `[reject]` BH4 `Download` w trakcie sprawdzenia daje `busy` i fazę `failed` — carried E3 (okno to setki ms, ponowny `InstallUpdate` działa)
    - `[low]` `[reject]` BH5 snapshot `update` bez powodu błędu i postępu — pola `{available, version, phase}` to treść wpisu (AD-16); powód i postęp to rozszerzenie dla wpisu 11.14, które i tak zmienia kontrakt
    - `[low]` `[reject]` BH6 `applying` bez wyjścia w tym wpisie — carried B2.11 (wyjście to `ApplyUpdate` z wpisu 11.14, jest w `Open`)
    - `[low]` `[reject]` BH7 redirect na dowolny host, dokument mówi „własny magazyn" — carried B1.6 (dokument `docs/release.md` mówi, że GitHub przekierowuje na swój magazyn i że `https`→`http` jest odrzucane; nie obiecuje listy hostów; w trybie nadpisania cel to loopback ustawiony przez właściciela procesu)
    - `[low]` `[reject]` BH8 `SweepLeftovers` nie czyści `staging\` po zabitym procesie dla innej wersji — sprawdzone w kodzie: czyści tylko katalog instalacji, a plik `.partial` innej wersji zostaje; zdarza się tylko po zabiciu procesu w trakcie pobrania, a następne pobranie tej samej wersji nadpisuje plik; poprawka to nowa gałąź sprzątania
    - `[false]` `[reject]` BH9 brak sposobu na wyłączenie Updatera — wpis tego nie wymaga (jedyne ustawienie to `update.repo`, bramka AD-17 wyłącza kontrolę bez `install.json`), a brak opcji to nie wada: zły wynik nie występuje
    - `[low]` `[reject]` BH10 trzy kopie konwersji nazwy enuma na camelCase i `static _ => "-"` w bramce — carried B2.9 (kosmetyka bez nazwanej szkody)
    - `[low]` `[reject]` BH11 `https`→`http` bez testu, stałe 15 s i 10 s w negatywnych przebiegach C, R i D, test tekstu źródła `CompositionRoot` — `https`→`http` wymaga nasłuchu TLS, a to zachowanie `SocketsHttpHandler` (jak B1.6); negatywne przebiegi mają też dodatnie asercje (wpis `updateCheckNoUpdate` z powodem, zaraz po nim), więc nie przechodzą bez uruchomienia kodu; test tekstu źródła carried G5
    - `[low]` `[reject]` BH12 tańsza poprawka DW-330 (czyszczenie oferty przy wyniku „nic") — carried: DW-330 zapisuje tę lukę i jej koszt (nowy Event, zmiana AD-17); to nie nowy błąd
    - `[low]` `[reject]` E1 wersje różniące się tylko wielkością liter — carried E9 i E15
    - `[low]` `[reject]` E2 `busy` w trakcie sprawdzenia — carried E3
    - `[low]` `[reject]` E3 po `releaseChanged` oferta zostaje, a ponowne `InstallUpdate` znów kończy błędem — sprawdzone w kodzie: faza `failed` z tą samą ofertą; samo się leczy przy następnym sprawdzeniu (start albo timer 24 h), bo nowsza wersja zmienia ofertę w `failed`; zdarza się tylko gdy nowe wydanie pojawi się między sprawdzeniem a kliknięciem; poprawka dokłada komendę `CheckForUpdate` w Orchestratorze
    - `[low]` `[reject]` E4 brak Eventu „nic nie znaleziono", więc oferta wycofanego release'u wisi — carried: DW-330
    - `[low]` `[reject]` E5 `Dispose` po 5 s zwalnia token przy trwającym rozpakowaniu — carried E5
    - `[low]` `[reject]` E6 `Task.Run` rzucający w `Start` przy `Download` nie wysyła `CommandFailed` — carried E2
    - `[low]` `[reject]` E7 zły hash przy istniejącym katalogu tej wersji z wcześniejszego pobrania zostawia go — sprawdzone w kodzie: ścieżka błędu nie dotyka `<v>`; ten katalog przeszedł wcześniej weryfikację sumy, a macierz mówi „brak `<v>\`" dla stanu bez wcześniejszego pobrania; usuwanie go zniszczyłoby dobry staging
    - `[low]` `[patch]` V1 `HostSelection.CreateOrchestrator` przekazuje `updateChecks` bez testu zachowania — sprawdzone: jedyny test fabryki biegnie z domyślnym `false`; dodane `The_production_orchestrator_passes_the_update_checks_flag_on` (`true` i `false`: `CheckForUpdate(0)` i timer `-2` tylko przy `true`)
    - `[low]` `[patch]` V2 `ShellOrigin.IsDevServer` bez testu wartości — sprawdzone: bramka dostaje stałą z kodu, a testy bramki wstrzykują wartość; dodane `The_test_build_is_not_a_dev_server_build` (`IsDevServer` fałsz, schemat `https`)
    - `[low]` `[reject]` V3 gałąź przywracania w `Place` (drugi `Directory.Move` zawodzi po przeniesieniu starego katalogu) bez testu — wymaga wstrzykiwanego przeniesienia (nowa powierzchnia) albo wyścigu z antywirusem; zdarza się rzadko, a skutek to katalog `.stale-*` sprzątany przy następnym pobraniu
    - `[low]` `[reject]` V4 `End()` po `_post` w `finally` — carried B1.2
    - `[low]` `[reject]` V5 reguła `https`→`http` bez testu — jak BH11 (wymaga nasłuchu TLS; zachowanie handlera)
    - `[false]` `[reject]` IA1 przebieg #2 zmienia tylko skrypt kontroli i osłabia oczekiwaną sekwencję faz — opis nie wskazuje złego wyniku: kod produktu bez zmian, a kolejność `idle → downloading → applying|failed` i przyczyny `updateState` są nadal sprawdzane; pierwszy snapshot `false||idle` jest wyścigiem kontroli (szybki stand-in), udowodnionym w `run-A.jsonl`
    - `[false]` `[reject]` IA2 w diffie jest zapisany `E2E verdict: fail` z przebiegu 1 i brak przebiegu E2E z wynikiem pass — to stan procesu: przebieg #2 robi osobna sesja E2E #2 (brief), plan nie wolno edytować werdyktu
    - `[false]` `[reject]` IA3 ścieżka bez nadpisania (prawdziwy GitHub, pobranie przez redirect) tylko jako logika jednostkowa — carried I2.7 (`verify` mówi „best-effort"; przebieg G czyta `releases/latest`, a prawdziwy release `v<semver>` to zbiorczy odbiór UM760)
    - `[false]` `[reject]` IA4 bramki (bez `install.json`, serwer dev) bez przebiegu na żywo — plan (Design Notes) uznaje to za nie dotyczy: exe poszedłby na dane użytkownika (AD-17)
    - `[false]` `[reject]` IA5 `Accept: application/octet-stream` przy pobraniu assetu zamiast `vnd.github+json` — carried E13 (decyzja `(auto)` planu)
    - `[false]` `[reject]` IA6 Shell nie wysyła `installUpdate`, kontrola robi to przez CDP — carried I2.2 (przycisk to wpis 11.14, „Never" w planie)

### 2026-11-26 — Review pass (Dev 11.13 #3, przebieg uzupełniający po poprawce kolejności wyniku i sprzątania)
- verdicts: 36 findings — high 0, medium 0, low 25, false 11, maybe-false 0
- lenses: blind-hunter, edge-case-hunter, verification-gap, intent-alignment, na diffie od `baseline_revision` (bez `_bmad-output`). Zmiana przebiegu #3 to `Updater.cs` (wynik pobrania idzie do `_post` po sprzątaniu, `Outcome`) i testy; reszta kodu bez zmian od poprzednich przeglądów, więc wiersze o tym samym miejscu i twierdzeniu są `carried`. BH, E, V i IA to kolejno Blind Hunter, Edge Case Hunter, Verification Gap, Intent Alignment.
- findings:
    - `[low]` `[reject]` BH1 `Download` w trakcie sprawdzenia dostaje `busy` i faza idzie w `failed` — carried E3
    - `[low]` `[reject]` BH2 `End()` po `_post`: szybki ponowny `Download` dostaje `busy`, test ponawia do 40 razy — carried B1.2 (po poprawce #3 wynik idzie po sprzątaniu, a `End()` nadal zaraz po nim; następny `InstallUpdate` czeka na snapshot i człowieka)
    - `[low]` `[reject]` BH3 brak limitu rozmiaru po rozpakowaniu, nieprzerywalne `ExtractToDirectory`, `Dispose` czeka 5 s — carried B1.4
    - `[low]` `[reject]` BH4 `Dispose` po 5 s zwalnia token przy trwającej operacji, `_running` bez bariery — carried E4 i E5
    - `[low]` `[reject]` BH5 `staging\` po zabitym procesie dla innej wersji nie jest czyszczony — carried BH8 z przeglądu #2
    - `[low]` `[reject]` BH6 brak kontroli wolnego miejsca — carried B1.4 i B2.8
    - `[low]` `[reject]` BH7 redirect na dowolny host https — carried B1.6
    - `[low]` `[reject]` BH8 po sumie nikt nie porównuje `ProductVersion` rozpakowanego exe z `command.Version` — paczkę buduje i publikuje właściciel repo (`package.ps1` stempluje wersję), przebieg A kontroli na żywo sprawdza `ProductVersion` nowego folderu, a podmiana assetu to DW-329; poprawka dokłada czytanie `FileVersionInfo` i nową przyczynę błędu
    - `[false]` `[reject]` BH9 walidacja `update.repo` odrzuca `a/b..c`, choć GitHub dopuszcza takie nazwy — odrzucenie `..` to wymóg wpisu (F18) i decyzja planu; test `a/b..c` przypina ją celowo; nazwa z pojedynczą kropką (`my.repo`, `.github`) przechodzi, co teraz sprawdza test
    - `[low]` `[reject]` BH10 `Download` bez `CommandFailed` po awarii `Task.Run`, brak straży na fazie `downloading` — carried E2
    - `[low]` `[reject]` BH11 snapshot nie niesie powodu błędu — carried BH5 z przeglądu #2
    - `[low]` `[reject]` BH12 brak wyłączenia sprawdzania, nagłówek `User-Agent`, limit 60 żądań/h bez `Retry-After` — carried BH9 z przeglądu #2 i B1.7
    - `[low]` `[reject]` BH13 `ParseIntent<InstallUpdate>(envelope, static _ => "-")` w bramce — carried B2.9
    - `[low]` `[reject]` BH14 testy wpięcia po tekście źródła, wyścig portu w teście transportu, brak testu `Place` z cofnięciem; `bridge.test.ts` ma nieużywaną zmienną `_update` — carried G5, B1.12, V3; nieużywana zmienna: `typecheck` przechodzi, `web/` nie ma skryptu lint, a destrukturyzacja służy do usunięcia pola (rzecz kosmetyczna)
    - `[false]` `[reject]` BH15 kontrola na żywo nie pobiera prawdziwego assetu GitHub przez redirect — carried I2.7 i BH11 z przeglądu #2 (`verify` mówi „best-effort"; prawdziwy release to zbiorczy odbiór UM760)
    - `[low]` `[reject]` E1 wersje różniące się wielkością liter i ścieżka Windows bez rozróżnienia wielkości — carried E9 i E15
    - `[low]` `[reject]` E2 zip-bomba w limicie 1 GiB — carried B1.4
    - `[low]` `[reject]` E3 `Dispose` albo limit czasu w trakcie `ExtractToDirectory` — carried B1.4 i E5
    - `[low]` `[reject]` E4 wynik w `finally`, a `End()` w zewnętrznym `finally` — jak BH2
    - `[low]` `[reject]` E5 `Task.Run` rzucający w `Start` przy `Download` — carried E2
    - `[low]` `[reject]` E6 `Dispose` w wyścigu ze startem operacji — carried E4
    - `[low]` `[reject]` E7 redirect z dozwolonego prefiksu na dowolny host — carried B1.6
    - `[low]` `[patch]` V1 `Dispose` w trakcie sprawdzenia i `Check`/`Download` po `Dispose` bez testu — luka tylko w testach (kod poprawny); dodane `Dispose_during_a_check_posts_nothing_and_logs_no_failure` i `A_check_and_a_download_after_dispose_never_reach_the_transport` (po `Dispose` `Download` odpowiada `busy` do zamkniętej pętli, więc test sprawdza, że transport nie dostaje żądania, a nie że nic nie idzie do kolejki)
    - `[low]` `[patch]` V2 klasyfikacja `fileError` (awaria dysku) bez testu — dodany `A_staging_folder_that_cannot_be_made_fails_with_a_file_error_and_leaves_nothing` (plik w miejscu folderu staging)
    - `[low]` `[patch]` V3 `update.repo` testowany tylko odrzuceniami, nazwa z kropką wewnątrz bez testu pozytywnego — dodany `Update_repo_accepts_a_name_with_a_dot_inside` (`owner/my.repo`, `owner/.github`, `o-w/a.b-c_d`)
    - `[low]` `[reject]` V4 test wpięcia `CompositionRoot` po tekście źródła — carried G5
    - `[low]` `[reject]` V5 `tools/check-update.ps1 -SelfTest` i fixture nie są uruchamiane przez żaden test ani workflow — `-SelfTest` to krok `Verification` planu i merge check zmiany `tools/*.ps1`, tak jak inne kontrole na żywo; nie ma złego wyniku do naprawienia
    - `[false]` `[reject]` IA1 wpis nie wskazuje nadawcy `DownloadUpdate`, diff dodaje Intent `InstallUpdate` — carried I2.2
    - `[false]` `[reject]` IA2 `update.repo` nie wskazuje serwera, jest osobna zmienna `MEDIASTATION_UPDATE_API` — carried I2.3
    - `[false]` `[reject]` IA3 wpięcie w `CompositionRoot` przypięte tekstem źródła, timer `-2` tylko na poziomie Orchestratora — carried G5 i I2.1
    - `[false]` `[reject]` IA4 „Debug nie sprawdza" jako stała `IsDevServer` bez przebiegu Debug — carried I2.4
    - `[false]` `[reject]` IA5 gałąź bez `install.json` bez przebiegu na żywo — carried IA4 z przeglądu #2 (powód w Design Notes)
    - `[false]` `[reject]` IA6 wygenerowane typy TS poza diffem — carried I2.8 (`npm run contracts` i `typecheck` przeszły też w tym przebiegu)
    - `[false]` `[reject]` IA7 zachowania ponad tekst wpisu (draft, prerelease, adresy assetów, ponowne pobranie, limity) — carried I2.5
    - `[false]` `[reject]` IA8 wynik pobrania i fazy w snapshocie sprawdzane przez dziennik, nie przez dane po drucie — carried I2.1 i I2.8
    - `[false]` `[reject]` IA9 przebieg G tylko opcjonalny — carried I2.7

## Design Notes

- Podział z wpisem 14 (decyzja 2026-11-26 (auto)): `verify` wpisu 13 wymaga przejść `idle → downloading → …` w snapshocie i katalogu wersji „po `DownloadUpdate`”, więc ten wpis buduje Intent `InstallUpdate` w Core, jego wpis na liście mostu i ramiona Orchestratora (`InstallUpdate` → `DownloadUpdate`, `UpdateStaged` → `applying`, `CommandFailed` → `failed`). Wpis 14 dokłada przycisk w Shell, wysłanie Intentu z OK i `ApplyUpdate` w ramieniu `UpdateStaged` (komentarz w `Orchestrator.Update.cs`). `applying` po `UpdateStaged` znaczy „nowa wersja rozpakowana, przełączenie w toku”.
- Nadpisanie API zmienną (decyzja 2026-11-26 (auto)): `verify` mówi o zmiennej środowiskowej hosta testowego, a AD-17 trzyma `update.repo` w `settings.json` data rootu. Repo zostaje w configu (kontrola pisze własne `owner/name`), a zmienna zmienia tylko origin i tylko na loopback, więc nie przekierowuje produktu na obcy serwer. Kontrola startuje exe przez `Start-Process` (zmienna dziedziczona), nie przez zadanie (Task Scheduler jej nie przekazuje, AD-17 „Odrzucone”).
- `prerelease` z JSON, nie z sufiksu: wersje kontroli mają sufiks (`0.0.1-check.<ts>`), a GitHub i tak nie zwraca prerelease w `releases/latest`.
- Kontrola `tools/check-update.ps1` (szkielet `check-supervise.ps1`):
  - Parametry: `-SelfTest`, `-LockWaitMinutes` (30), `-LogsDir`, `-LockPath`, `-EvidenceDir`, `-GitHub` (przełącznik przebiegu G).
  - 0 preflight: `Wait-ForegroundLock` z zatrzymaniem na powodzie, mutex, obcy `MediaStation.exe` (`Get-PreflightReason`), hash `config/` użytkownika, czy jest `Programs\MediaStation`.
  - 1 paczki: `package.ps1` N = `0.0.0-check.<stamp>` i N+1 = `0.0.1-check.<stamp>` do `<tmp>\pkg`.
  - 2 instalacja N: `install.ps1 -Package -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName MediaStation-Check-<unique>`; zadania nie uruchamia; `Write-CheckConfig` z kafelkiem `native` bez exe, a w `settings.json` `update.repo = "check-owner/mediastation-check"`.
  - 3 serwer: `HttpListener` na `http://localhost:<wolny port>/` w osobnym runspace; `GET /repos/check-owner/mediastation-check/releases/latest` daje JSON z pliku stanu (tag, `draft:false`, `prerelease:false`, assety z `http://localhost:<port>/download/<nazwa>`) albo 404; `GET /download/<nazwa>` daje plik z katalogu serwera; każde żądanie (metoda, ścieżka, status, `User-Agent`, czy jest `Authorization`) do `requests.jsonl`.
  - Start w każdym przebiegu: `Start-Process <tmp>\install\<N>\MediaStation.exe` (bez argumentów) z `MEDIASTATION_UPDATE_API=http://localhost:<port>` i `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=<wolny port spoza Get-UserCdpPorts>`, obie zmienne usuwane w `finally` przebiegu; koniec przez `CloseMainWindow`, potem `Stop-ProcessesUnder -Folder <tmp>`.
  - Wysłanie Intentu: CDP do strony shella i `Runtime.evaluate` `chrome.webview.postMessage({v:1,type:'installUpdate',payload:{}})`.
  - A (dobra paczka): serwer z N+1; asercje z pierwszego AC, plus brak `.partial-*`, staging bez zipu, `User-Agent` `MediaStation/N`.
  - B (zła suma): `<N+1>\` usunięty przez kontrolę, `.sha256` z odwróconym pierwszym znakiem hasha; asercje z drugiego AC.
  - C (ten sam): tag `v<N>`; `updateCheckNoUpdate {reason: notNewer}`, brak `updateAvailable` 15 s po wyniku, snapshot `available:false`.
  - R (odrzucona): `<tmp>\data\rejected-versions.json` z N+1, serwer z N+1; `updateCheckNoUpdate {reason: rejected}`.
  - D (sieć): serwer zatrzymany, port zamknięty; `warn updateCheckFailed`, proces żyje 10 s po wpisie.
  - G (`-GitHub`, best-effort): `settings.json` z domyślnym `update.repo`, bez `MEDIASTATION_UPDATE_API`; w 60 s dokładnie jeden z `updateCheckNoRelease`, `updateCheckNoUpdate`, `updateAvailable`, `updateCheckFailed`; wynik w `REMARK`, bez wpływu na werdykt poza brakiem wpisu. Brak pobrania w G (kontrola nie wysyła `installUpdate`).
  - Poziomy: `warn`/`error` spoza listy przebiegu to problem; dozwolone `appIconMissing` zawsze, `updateChecksumMismatch` i `commandFailed` w B, `updateCheckFailed` w D (i w G).
  - `finally`: zmienne, `Unregister-ScheduledTask`, serwer, `Stop-ProcessesUnder`, `Get-StartPids` przed usunięciem `<tmp>`, kopia logów kontroli do dowodów, asercje z trzeciego AC, usunięcie `<tmp>`.
  - Bramka „bez `install.json`” nie ma przebiegu na żywo: exe bez `install.json` biegnie na domyślnym data roocie użytkownika (jego config, log i adopcja jego przeglądarek), co zakazuje AD-17. Pokrywają ją testy `UpdateGate` i wpięcia.

## Verification

**Commands:**
- `dotnet test` -- expected: wszystko zielone; porażki tylko w `ForegroundTextSinkNotepadTests` albo `OskWindowCornerHoverTests` (pulpit) zapisane z nazwą i liczbą powtórzeń, nie blokują.
- W `web/`: `npm ci` (gdy brak `node_modules`), `npm run contracts`, `npm run typecheck`, `npm test` -- expected: każde exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest` oraz `pwsh -NoProfile -File tools/check-update.ps1 -SelfTest` -- expected: `SELFTEST PASS`, exit 0.
- Merge checks (zmiana `tools/*.ps1`): `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w PowerShell 5.1 i w pwsh 7 -- expected: każde exit 0.
- `git status --short` -- expected: brak `artifacts/`, `web/contracts/` i plików tymczasowych w zmianach.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` -- expected: `VERDICT PASS`, exit 0 (kroki 0–3, przebiegi A, B, C, R, D i cleanup); dowody w `<LogsDir>\check-update-evidence-<stamp>`.
- `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` -- expected: `VERDICT PASS`, exit 0; `REMARK` przebiegu G zapisany w planie (dziś oczekiwane `updateCheckNoRelease`, bo repo nie ma release'u bez sufiksu).
- Odczyt best-effort: `Invoke-WebRequest -UseBasicParsing -Uri https://api.github.com/repos/fpiechowski/mediastation/releases/latest -Headers @{ 'User-Agent' = 'MediaStation-check'; Accept = 'application/vnd.github+json' } -SkipHttpErrorCheck` (pwsh 7) -- expected: status zapisany w planie (404 przy braku release'u to wynik poprawny, nie porażka).
- Nie dotyczy: start exe bez `install.json` na żywo (powód w Design Notes); prawdziwy release `v<semver>` z paczką (decyzja użytkownika, AGENTS.md) idzie do zbiorczego odbioru na UM760 razem z wpisem 14.

## Auto Run Result

- 2026-11-26, Plan 11.13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `bmad-build-auto` z `Halt after planning.`; plan przeszedł bramkę READY FOR DEVELOPMENT, status `ready-for-dev`. Ryzyko `medium` (z wpisu, badanie nie dało powodu do podniesienia).
- Decyzje (auto) 2026-11-26: Intent `InstallUpdate`, jego wpis na liście mostu i ramiona Orchestratora (`downloading`, `applying` po `UpdateStaged`, `failed`) w tym wpisie, a przycisk i `ApplyUpdate` we wpisie 14; nadpisanie API tylko zmienną `MEDIASTATION_UPDATE_API` i tylko na loopback, zła wartość wyłącza Updater; własna wersja z nazwy katalogu wersji, nie z `AppVersion()`; `CheckForUpdate` i timer dobowy z `cmdId` 0 i `timerId` -2; `prerelease` z JSON release'u, nie z sufiksu wersji; nieczytelna lista odrzuconych to brak oferty; istniejący katalog nowej wersji jest zastępowany; nowe wpisy rejestru DW-329 (brak podpisu paczki) i DW-330 (brak cofnięcia oferty).
- Nie dotyczy na żywo: exe bez `install.json` (biegłby na danych użytkownika); prawdziwy release `v<semver>` (decyzja użytkownika).

### Dev 11.13 (2026-11-26, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

- **Zmiana:** Updater (`CheckForUpdate`, `DownloadUpdate`) jako wykonawca w App za portem `IUpdaterPort` i transportem `IUpdateTransport`; czysta logika w `Core/Update` (`UpdateGate`, `UpdateEndpoint`, `GitHubRelease`, `UpdateOffer`, `Sha256File`); stan `update` w Orchestratorze (`idle → downloading → applying | failed`, Intent `InstallUpdate`, timer dobowy `-2`); pole `update` w snapshocie, kontraktach AD-16 i typach TS; walidacja `update.repo` bez `..` (F18); kontrola `tools/check-update.ps1`; sekcja „The Updater" w `docs/release.md`; DW-329 i DW-330.
- **Pliki:** zob. `git diff 237364b` — `src/MediaStation.Core/{Update,Contracts,Orchestrator,Config,Ports}`, `src/MediaStation.App/{Update,Orchestrator,Shell,Hosts,CompositionRoot.cs}`, `web/shell/src/bridge.ts` z testami, `tests/` (Core i App), `tools/check-update.ps1` z fixture, `tools/check-shell-long-title.ps1`, `docs/release.md`, `deferred-work.md`.
- **Przegląd (thorough, 4 soczewki):** 56 wyników — high 0, medium 1, low 41, false 14, maybe-false 0. Patche: 27 wiersze (m.in. zerwane połączenie jako `network`, `cause` w `releaseChanged`, normalizacja origin nadpisania, sprzątanie `.partial-*`/`.stale-*` po awarii, limity przekazywane transportowi w teście, test `LogUpdate`, typowana lista faz w `bridge.ts`, mocniejsze asercje kontroli, jeden `installUpdate` przez CDP, dokument). Odroczone: B1.5 (brak podpisu paczki, DW-329). Odrzucone z powodem: wiersze `reject` w logu wyżej (wyścigi tylko przy zamykaniu, kolejkowanie operacji, rozmiar po rozpakowaniu, wersje różniące się wielkością liter, kosmetyka, konwencja testów wpięcia, opisy audytora).
- **Zalecenie przeglądu uzupełniającego:** `false`. Zapatchowane: 1 `medium` (typowana lista faz w TS) i 0 `high`; reszta `low`.
- **Weryfikacja (po patchach):** `dotnet test` (cała solucja) 5241 zielonych, 0 błędów, także `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests`; w `web/`: `npm run contracts`, `typecheck`, `npm test` (52 pliki, 2026 testów) bez błędów; `tools/check-update.ps1 -SelfTest` w PS 5.1 i pwsh 7: 45 przypadków; `check-checks-module.ps1` i `check-run-entries.ps1` w PS 5.1 i pwsh 7: exit 0; `git status` bez `artifacts/`, `web/contracts/` i plików tymczasowych. Audyt macierzy: każdy wiersz macierzy I/O ma test, który działał (Updater: `UpdaterTests`; Orchestrator: `OrchestratorUpdateTests`; walidacja: `ConfigValidationTests`; bramka: `UpdateLogicTests`, `UpdaterSetupTests`).
- **Nie robiono (etap E2E):** przebieg `tools/check-update.ps1` na żywo (paczki, instalacja, exe, serwer), przebieg G i odczyt `releases/latest` prawdziwego GitHub.
- **Ryzyka resztkowe:** kontrola na żywo nie była uruchomiona, więc kształt wpisów logu w prawdziwym exe sprawdzą dopiero E2E (test pętli i fixture opisują go tak samo); `applying` nie ma wyjścia do wpisu 11.14; paczka nie ma podpisu (DW-329); oferta wisi do restartu po wycofaniu release'u (DW-330).
- **Decyzje (auto) 2026-11-26:** pobranie assetu z `Accept: application/octet-stream` (adres `browser_download_url` to zwykłe pobranie, nie API); `cause` w `updateDownloadFailed` dla `releaseChanged`; sprzątanie `.partial-*` i `.stale-*` na początku pobrania; `UpdateEndpoint` zapisuje origin tak, jak `Uri` (`:80` znika), a port > 65535 wyłącza Updater.

### Dev 11.13 #2 (2026-11-26, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

- **Przyczyna porażki E2E 1:** `Get-RunEntries` rzuca `no mediastation-*.jsonl`, gdy katalog logów kontroli jest jeszcze pusty (data root kontroli jest nowy), a `Wait-For` nie łapie wyjątku z warunku. Przypuszczenie z E2E 1 się potwierdziło. Kod produktu bez zmian.
- **Poprawka (tylko `tools/check-update.ps1`):** nowa funkcja `Get-RunEntriesIfLogged` (brak katalogu, brak pliku `mediastation-*.jsonl` albo plik zajęty do zapisu = brak wpisów, czekanie trwa do własnego terminu) w każdym warunku `Wait-For` na wpisy logu: `Invoke-Run`, `Wait-Entry`, oba czekania na fazę `applying`/`failed` i czekanie przebiegu G.
- **Drugi błąd kontroli, ujawniony dopiero przez pierwszy przebieg na żywo:** ocena oczekiwała pierwszego snapshotu `false||idle` przed ofertą. Szybki stand-in odpowiada przed pierwszą publikacją snapshotu (`rev 2` już z `available: true`; log `run-A.jsonl`), więc to wyścig kontroli, nie błąd Updatera. Snapshot przed ofertą jest teraz opcjonalny w przebiegach A i B; kolejność `idle → downloading → applying|failed` i przyczyny `updateState` nadal są sprawdzane.
- **Regresja:** `-SelfTest` ma 6 nowych przypadków (4 dla `Get-RunEntriesIfLogged`: brak katalogu, pusty katalog, plik innego pid, plik z przebiegiem; 2 dla A i B bez wiodącego snapshotu); razem 51 przypadków w PS 5.1 i pwsh 7. Sam kod `Get-RunEntries` bez zmian.
- **Przebiegi na żywo (UM760, po poprawce):** `powershell ... tools/check-update.ps1` — `VERDICT PASS` (kroki 1–3, A, B, C, R, S, D, Z); `pwsh ... tools/check-update.ps1 -GitHub` — `VERDICT PASS` z przebiegiem G (`REMARK`: `updateCheckNoRelease`). Dowody: `%LOCALAPPDATA%\MediaStation\logs\update-evidence-20261126061952` i `...062118`. To nie jest werdykt E2E: robi go osobna sesja E2E #2.
- **Merge checks:** `check-checks-module.ps1` i `check-run-entries.ps1` w PS 5.1 i pwsh 7: exit 0. `git status`: tylko `tools/check-update.ps1` i ten plan (przed przeglądem).
- **Przegląd uzupełniający (thorough, 4 soczewki, diff od `baseline_revision`):** 30 wyników — high 0, medium 0, low 23, false 7, maybe-false 0 (wiersze w `## Review Triage Log`, drugi przebieg). Patche: 2 (oba low): test `HostSelectionTests.The_production_orchestrator_passes_the_update_checks_flag_on` (flaga `updateChecks` fabryki produkcyjnej) i `The_test_build_is_not_a_dev_server_build` (`ShellOrigin.IsDevServer`); zmieniono tylko `tests/MediaStation.Core.Tests/HostSelectionTests.cs`. Odroczone: 0 nowych. Odrzucone z powodem: pozostałe wiersze w logu; większość `carried` z pierwszego przeglądu (kod produktu nie zmienił się).
- **Zalecenie przeglądu uzupełniającego:** `false` (zapatchowane: 0 `high`, 0 `medium`, 2 `low`).
- **Weryfikacja po patchach:** `dotnet test` (cała solucja): 5247 zielonych, 0 błędów, 1 pominięty (`Dw301_burst_measurement_opt_in`) w trzech kolejnych przebiegach; w jednym wcześniejszym przebiegu po patchu były 2 błędy, których nazw nie zapisano (wyjście przycięte), a trzy następne przebiegi były zielone — przypuszczalnie testy pulpitu (`ForegroundTextSinkNotepadTests` / `OskWindowCornerHoverTests`, plan zezwala na ich niestabilność), niepotwierdzone; Build lead i tak puszcza `dotnet test` trzy razy przed merge. W `web/`: `npm run contracts`, `typecheck`, `npm test` (52 pliki, 2026 testów) exit 0. `check-update.ps1 -SelfTest` w PS 5.1 i pwsh 7: 51 przypadków. Audyt macierzy I/O: bez zmian względem Dev #1 (kod produktu bez zmian; wiersze pokrywają `UpdaterTests`, `OrchestratorUpdateTests`, `ConfigValidationTests`, `UpdateLogicTests`, `UpdaterSetupTests`, wszystkie wykonane).
- **Ryzyka resztkowe:** jak w Dev #1; werdykt E2E robi osobna sesja E2E #2 na końcowym HEAD (zmieniły się `tools/check-*` i testy).

### Dev 11.13 #3 (2026-11-26, ran on UM760: MEDIASTATION, F7BSI, EliteMini Series)

- **Przyczyna flake'a:** testy `UpdaterTests` miały już własny katalog `ms-updater-<guid>` i żaden inny test nie dotyka `ms-updater-*`, więc nie było wspólnego folderu. Wyścig siedział w kodzie produktu: `Updater.DownloadCoreAsync` wysyłał wynik (`CommandFailed`, `UpdateStaged`) do kolejki w ciele `try`, a sprzątanie (`.partial-*` w katalogu instalacji, `.zip` i `.sha256` w staging) szło dopiero w `finally`. Test, który odebrał wynik i od razu sprawdzał katalogi (`AssertNothingLeft`, `Assert.Empty(Directory.GetDirectories(InstallRoot, ".*"))`), trafiał czasem w jeszcze nieposprzątany katalog. Odtworzone: `dotnet test tests/MediaStation.App.Tests` w 1 z 5 przebiegów, `UpdaterTests.cs:565`; sam `UpdaterTests` (12 przebiegów) nie padał, bo wyścig wymaga obciążenia.
- **Poprawka produktu (`src/MediaStation.App/Update/Updater.cs`):** wynik pobrania czeka w `Outcome` i idzie do `_post` dopiero na końcu `finally`, po sprzątaniu. Odpowiedzi przed pierwszym plikiem (`busy`, `badVersion`, `unexpected`) idą od razu. Konsument wyniku (Orchestrator) widzi więc czysty staging także w produkcji.
- **Regresja:** `A_failed_download_posts_its_result_only_after_the_cleanup` i `A_staged_download_posts_its_result_only_after_the_cleanup` sprawdzają katalogi w chwili wysłania wyniku (nowy argument `onPost` w `Create`). Oba padają na kodzie z HEAD 87a2157 i przechodzą po poprawce.
- **Weryfikacja:** `dotnet test tests/MediaStation.App.Tests` 10 razy po poprawce: 297 zielonych, 0 błędów w każdym. Pełne `dotnet test` 3 razy: 5250 testów, 5249 zielonych, 0 błędów, 1 pominięty (`Dw301_burst_measurement_opt_in`) w każdym przebiegu; `ForegroundTextSinkNotepadTests` i `OskWindowCornerHoverTests` nie padły. `web/` i `tools/` bez zmian, więc ich kontrole nie były powtarzane.
- **E2E:** zmienił się `src/` (`Updater.cs`), więc przebieg `tools/check-update.ps1` na żywo trzeba powtórzyć; werdykt E2E tego planu nie został ruszony.

- **Przegląd (thorough, 4 soczewki, diff od `baseline_revision`, przebieg uzupełniający Dev #3):** 36 wyników — high 0, medium 0, low 25, false 11, maybe-false 0. Patche: 3 (wszystkie low, tylko testy): `Dispose_during_a_check_posts_nothing_and_logs_no_failure`, `A_check_and_a_download_after_dispose_never_reach_the_transport`, `A_staging_folder_that_cannot_be_made_fails_with_a_file_error_and_leaves_nothing` (`UpdaterTests`) i `Update_repo_accepts_a_name_with_a_dot_inside` (`ConfigValidationTests`). Odroczone: 0 nowych. Odrzucone z powodem: pozostałe wiersze w `## Review Triage Log` (większość `carried` z przeglądów #1 i #2; nowe: BH8 `ProductVersion` paczki, BH9 `..` w nazwie repo, V5 `-SelfTest` poza CI).
- **Zalecenie przeglądu uzupełniającego:** `false` (przebieg uzupełniający; zapatchowane: 0 `high`).
- **Weryfikacja po przeglądzie:** `dotnet test` (cała solucja) 3 razy po poprawce produktu: 5250 testów, 5249 zielonych, 0 błędów, 1 pominięty. Po dodaniu testów z przeglądu: `UpdaterTests` 55 zielonych, `ConfigValidationTests` 293 zielone, pełny `dotnet test`: 5256 testów, 5255 zielonych, 0 błędów, 1 pominięty (`Dw301_burst_measurement_opt_in`). W `web/`: `npm run contracts`, `typecheck`, `npm test` (52 pliki, 2026 testów) exit 0. `check-update.ps1 -SelfTest` w PS 5.1 i pwsh 7: 51 przypadków; `check-checks-module.ps1` i `check-run-entries.ps1` w PS 5.1 i pwsh 7: exit 0. Audyt macierzy I/O bez zmian: wiersze pokrywają `UpdaterTests`, `OrchestratorUpdateTests`, `ConfigValidationTests`, `UpdateLogicTests`, `UpdaterSetupTests`, wszystkie wykonane.
- **Ryzyka resztkowe:** jak w Dev #1 i #2; po zmianie `src/` (`Updater.cs`) werdykt E2E trzeba powtórzyć na końcowym HEAD (kontrola na żywo nie była w tym przebiegu uruchamiana).

## E2E checks

- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26, ok. 07:14-07:17 (czas lokalny).
- HEAD: `6f7d3a7d0f6c2a9bafa6a7c282cd2d803094c4a3`. Stan wyjściowy: brak procesów `MediaStation.exe`, brak `%LOCALAPPDATA%\Programs\MediaStation`, brak zadań `MediaStation-Check-*`.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Przebieg na żywo A-D, R (pełna kontrola) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` | **fail** (exit 1) | `VERDICT FAIL (1 problems)`: `run aborted: no mediastation-*.jsonl in ...\data\logs`. Kroki 1 packages, 2 install, 3 server: pass. Przebieg A przerwany, B, C, R, D nie ruszyły. Dowody: `%LOCALAPPDATA%\MediaStation\logs\update-evidence-20261126061423` |
| Przebieg G i pełna kontrola w pwsh 7 | `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` | **fail** (exit 1) | Ten sam błąd, ten sam krok (run A). Dowody: `...\update-evidence-20261126061541` |
| Odczyt best-effort GitHub | `Invoke-WebRequest ... https://api.github.com/repos/fpiechowski/mediastation/releases/latest -SkipHttpErrorCheck` (pwsh 7) | **pass** | HTTP 404 `{"message":"Not Found",...}`: repo nie ma release'u (wynik poprawny wg planu) |
| Gałąź bez `install.json` | nie dotyczy na żywo | not-applicable | powód w Design Notes (exe poszedłby na dane użytkownika) |
| Izolacja (AC 3), obie próby | asercje w `finally` | pass (wycinkowo) | `Programs\MediaStation` nie powstał, brak zadań `MediaStation-Check-*` po przebiegu, brak wpisu `start` z pidami kontroli w logu użytkownika (nie ma nawet pliku `mediastation-2026-11-26.jsonl` tam), `Z cleanup: pass` |

Nie wykonano na żywo (przez błąd kontroli): przebiegi A (dobra paczka), B (zła suma), C (ten sam), R (odrzucona), D (sieć), G (GitHub z domyślnym repo), czyli drugie i pierwsze kryterium akceptacji. Gałęzie `updateAvailable`, `downloading`, `applying`, `failed`, `updateChecksumMismatch` i `.sha256` z prawdziwego pakietu nie wystąpiły na żywo.

Co pokazał przebieg A przed przerwaniem (z `run-A.jsonl`): exe z katalogu wersji `0.0.0-check...` wystartował z `install.json` i data rootem kontroli, bramka przepuściła Updater: `info updateApiOverride {api: http://localhost:<port>/repos/check-owner/mediastation-check/releases/latest}` i `info updateCheck {api, current: 0.0.0-check...}`. Logi poszły do `<data root>\logs`, a nie do logu użytkownika. Do pierwszego żądania HTTP i do `snapshotPublished` nie doszło, bo kontrola zamknęła aplikację po 0,7 s.

### Porażka: kontrola przerywa przebieg A przed powstaniem logu

- Oczekiwane: `Invoke-Run` czeka do 60 s na `snapshotPublished` (`tools/check-update.ps1:589`).
- Zaobserwowane: w obu uruchomieniach (PS 5.1 i pwsh 7) `run aborted: no mediastation-*.jsonl in <tmp>\data\logs` ok. 0,2 s po `Start-Process`. Log aplikacji miał `start` o 06:15:08.002Z, a kontrola odczytała katalog wcześniej; potem `finally` zamknęło aplikację (`stop {exitCode: 0}` o 06:15:08.728Z).
- Prawdopodobna przyczyna (przypuszczenie): `Get-RunEntries` (`tools/MediaStation.Checks.psm1:123-124`) rzuca `no mediastation-*.jsonl`, gdy katalog logów jest jeszcze pusty, a `Wait-For` (l.83-94) nie łapie wyjątku z warunku, więc pierwsza ocena warunku przerywa cały przebieg zamiast czekać. Inne kontrole mają tu logi wcześniej, bo ich katalog logów już ma plik z poprzednich przebiegów; data root kontroli jest nowy i pusty. Poprawka leży w `tools/check-update.ps1` (np. warunek w `Wait-For` owinięty w `try/catch` albo sprawdzenie `Test-Path` na plik przed `Get-RunEntries`); kod produktu na tym etapie nie wykazał błędu.
- `-SelfTest` tego nie wykrył, bo nie uruchamia aplikacji.

E2E verdict: fail

### Attempt 2

- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26, 07:38-07:41 (czas lokalny).
- HEAD: `d613c1124612ed635591be6826e821167962cc52`. Stan wyjściowy: drzewo czyste, brak procesów `MediaStation.exe`, brak `%LOCALAPPDATA%\Programs\MediaStation`.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Przebiegi na żywo A, B, C, R, D, kroki 1-3, S, Z (Windows PowerShell 5.1) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` | **pass** (exit 0) | `VERDICT PASS`; A (dobra paczka: `updateAvailable`, fazy `idle`, `downloading`, `applying`, `<N+1>\MediaStation.exe` z `ProductVersion` N+1), B (zła suma: `updateChecksumMismatch`, `commandFailed`, `failed`, brak `<N+1>\` i `.partial-*`), C (ten sam), R (odrzucona), D (sieć), S (żądania serwera: `User-Agent`, brak `Authorization`), Z (izolacja) wszystkie pass. Dowody: `%LOCALAPPDATA%\MediaStation\logs\update-evidence-20261126063813` |
| To samo w pwsh 7 plus przebieg G | `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` | **pass** (exit 0) | `VERDICT PASS`, wszystkie przebiegi jak wyżej plus G (publiczne API). `REMARK` G: `updateCheckNoRelease`. Dowody: `...\update-evidence-20261126063941` |
| Odczyt best-effort GitHub | `Invoke-WebRequest ... https://api.github.com/repos/fpiechowski/mediastation/releases/latest -SkipHttpErrorCheck` (pwsh 7) | **pass** | HTTP 404 `{"message":"Not Found"...}`: repo nie ma release'u (wynik poprawny wg planu) |
| Izolacja (AC 3) | krok Z obu przebiegów, plus kontrola po przebiegu | **pass** | `Z cleanup: pass`; `Programs\MediaStation` nie istnieje; brak procesów `MediaStation.exe`; `config/` użytkownika bez zmian i brak wpisu `start` z pidami kontroli (asercje kontroli); serwer nie dostał `Authorization` (krok S) |
| Gałąź bez `install.json` | nie dotyczy na żywo | not-applicable | powód w Design Notes (exe poszedłby na dane użytkownika, AD-17); pokrywają ją testy `UpdateGate` i wpięcia |
| Prawdziwy release `v<semver>` z paczką, pobranie z GitHub przez redirect | nie dotyczy | not-applicable | repo nie ma release'u (404); decyzja użytkownika, idzie do zbiorczego odbioru UM760 |

Gałęzie, które wystąpiły na żywo: `updateAvailable`, `downloading`, `applying`, `failed`, `updateChecksumMismatch`, `updateCheckNoUpdate` (`notNewer`, `rejected`), `updateCheckFailed` (brak sieci), `updateCheckNoRelease` (G, publiczne API). Gałęzie, które nie wystąpiły na żywo: bramka `notInstalled`, `devServer`, `currentVersionInvalid`, `apiOverrideInvalid`; `releaseChanged`, `badPackage`, `checksumFileInvalid`, `versionDirBusy` (tylko testy jednostkowe `UpdaterTests`, `UpdateLogicTests`, `UpdaterSetupTests`).

E2E verdict: pass

### Attempt 3

- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-26, 08:26-08:30 (czas lokalny).
- HEAD: `801c850dc8ee7c4fbe52855078baea2dfc9cc833` (po poprawce Dev #3: wynik pobrania idzie do kolejki po sprzątaniu). Stan wyjściowy: drzewo czyste, brak procesów `MediaStation.exe`, brak `%LOCALAPPDATA%\Programs\MediaStation`, brak zadań `MediaStation-Check-*`. Uwaga: `status` planu to `done`, nie `built` (ustawił go Ticket lead); brief nakazuje przebieg, więc go wykonano.

| Scenariusz | Polecenie | Wynik | Dowód |
|---|---|---|---|
| Przebiegi na żywo A, B, C, R, D, kroki 1-3, S, Z (Windows PowerShell 5.1) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1` | **pass** (exit 0) | `VERDICT PASS`; A (dobra paczka), B (zła suma), C (ten sam), R (odrzucona), D (sieć), S (żądania serwera), Z (izolacja) pass. Dowody: `%LOCALAPPDATA%\MediaStation\logs\update-evidence-20261126072615` |
| To samo w pwsh 7 plus przebieg G | `pwsh -NoProfile -File tools/check-update.ps1 -GitHub` | **pass** (exit 0) | `VERDICT PASS`, wszystkie przebiegi plus G (publiczne API). `REMARK` G: `updateCheckNoRelease`. Dowody: `...\update-evidence-20261126072745` |
| Odczyt best-effort GitHub | `Invoke-WebRequest ... releases/latest -SkipHttpErrorCheck` (pwsh 7) | **pass** | HTTP 404 `{"message":"Not Found"...}`: repo nie ma release'u (wynik poprawny wg planu) |
| Izolacja (AC 3) | krok Z obu przebiegów, plus kontrola po przebiegach | **pass** | `Z cleanup: pass`; `Programs\MediaStation` nie istnieje; brak procesów `MediaStation.exe` i zadań `MediaStation-Check-*`; `git status` czysty; asercje kontroli: `config/` bez zmian, brak wpisu `start` z pidami kontroli, brak `Authorization` (krok S) |
| Gałąź bez `install.json` | nie dotyczy na żywo | not-applicable | powód w Design Notes (exe poszedłby na dane użytkownika, AD-17); pokrywają ją testy `UpdateGate` i wpięcia |
| Prawdziwy release `v<semver>` z paczką, pobranie z GitHub przez redirect | nie dotyczy | not-applicable | repo nie ma release'u (404); decyzja użytkownika, zbiorczy odbiór UM760 |

Gałęzie, które wystąpiły na żywo: `updateAvailable`, `downloading`, `applying`, `failed`, `updateChecksumMismatch`, `updateCheckNoUpdate` (`notNewer`, `rejected`), `updateCheckFailed` (brak sieci), `updateCheckNoRelease` (G). Gałęzie, które nie wystąpiły na żywo: bramka `notInstalled`, `devServer`, `currentVersionInvalid`, `apiOverrideInvalid`; `releaseChanged`, `badPackage`, `checksumFileInvalid`, `versionDirBusy` (tylko testy jednostkowe).

E2E verdict: pass
