---
title: 'Release workflow w GitHub Actions: tag v<semver> daje GitHub Release z zipem i .sha256, a MediaStation.exe raportuje wersję z tagu'
type: 'feature'
ticket: '10'
created: '2026-11-26'
status: 'ready-for-dev'
baseline_revision: '0758d5404ca4390085942fd4180f0293c83f96e6'
route: 'full'
route_source: 'pinned'
risk: 'medium'
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad/custom/languages.toml'
warnings: ['oversized']
deferred: []
---

<intent-contract>

## Intent

**Problem:** Done when 5 epiki (AD-13, AD-17) nie ma pokrycia. W repo nie ma `.github/workflows/`, więc tag `v<semver>` nie daje GitHub Release. Paczka z `tools/package.ps1` (wpis 11.1) nie ma pliku `.sha256`, a `MediaStation.exe` nie ma `--version`. Updater (wpis 13) potrzebuje obu, bo porównuje semver i sprawdza sumę.

**Approach:** Nowy `.github/workflows/release.yml` (jedyny CI): tag `v*`, runner Windows, testy Core i web, potem `tools/package.ps1` z wersją z tagu, potem weryfikacja paczki nową kontrolą `tools/check-release-package.ps1`, na końcu `gh release create` z dwoma assetami. `tools/package.ps1` dopisuje `<zip>.sha256` i sprawdza `ProductVersion`. `MediaStation.exe --version` wypisuje wersję na stdout i kończy się kodem `Ok` przed `install.json`, logiem i mutexem. Test xunit parsuje YAML workflow i pilnuje jego kształtu.

## Boundaries & Constraints

**Always:**
- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), ustalona komendą z AGENTS.md 2026-11-26.
- Jeden skrypt pakowania: `tools/package.ps1`. Woła go workflow i każda kontrola instalacji. Decyzja 2026-11-26 (auto): bez zmiany nazwy na `tools/package-release.ps1`, bo ma 5 wywołujących (`check-install.ps1`, `check-supervise.ps1`, `check-hotfix-driver.ps1`, `check-audio-tiles.ps1`, dokumentacja `install.ps1`), a intencja wpisu (workflow i instalacja lokalna na tym samym poleceniu) jest spełniona. `verify` wpisu z `package-release.ps1` czytaj jako `package.ps1`.
- Wersja z tagu: `GITHUB_REF_NAME` musi pasować do `^v(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)$`; wersja to grupa 1. Do kroków `run` idzie przez `env:` (`VERSION`), nigdy przez `${{ }}` w treści skryptu.
- Tag z sufiksem `-…` daje release `--prerelease` (decyzja 2026-11-26 (auto)): `releases/latest` pomija prerelease, więc tag testowy `v0.0.0-test.1` nigdy nie trafi do Updatera.
- Workflow: `permissions: contents: write` tylko tam; jedyne akcje to `actions/checkout`, `actions/setup-dotnet` (`global-json-file: global.json`), `actions/setup-node` (`node-version: '24'`, cache npm z `web/package-lock.json`), każda na bieżącym tagu major (`gh api repos/actions/<name>/releases/latest --jq .tag_name`); publikacja przez preinstalowane `gh` z `GH_TOKEN: ${{ github.token }}`, bez akcji zewnętrznych i bez innych sekretów.
- Testy w workflow (decyzja 2026-11-26 (auto)): `dotnet test --project tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj -c Release`. Bez `MediaStation.App.Tests`: te testy potrzebują prawdziwego pulpitu (Notepad, okna OSK, hooki), a runner go nie gwarantuje; wpis mówi „`dotnet test` (Core)”. Web: w `web/` `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test`.
- `--version`: tylko jako jedyny argument; stdout dostaje dokładnie jedną linię z wersją (`AssemblyInformationalVersion`, ta sama funkcja co pole `version` wpisu `start`), kod `Ok` (0). Bez odczytu `install.json`, bez logu, bez mutexu, bez WebView2, bez okna.
- Skrypty `tools/*.ps1` działają w Windows PowerShell 5.1 i w pwsh 7; teksty w `docs/`, komentarze, wyjście skryptów i nazwy po angielsku; plan po polsku.
- Wszystkie wpisy `hitl = false`.

**Never:**
- Push tagu albo gałęzi, tworzenie, zmiana lub usuwanie GitHub Release, `gh release` albo `gh workflow run` na `fpiechowski/mediastation`. Odczyt publicznych repo (`actions/*`, `rhysd/actionlint`) jest dozwolony.
- Instalacja do `%LOCALAPPDATA%\Programs\MediaStation`, zapis `config\` użytkownika, cudze zadania i procesy.
- Zmiana `architecture-mediastation.md` (czytają ją inne sesje).
- Nowy kod wyjścia; `AttachConsole` albo zmiana `OutputType` z `WinExe`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Wersja | `MediaStation.exe --version`, stdout przekierowany | jedna linia `<wersja>` (paczka `0.0.0-test.1` → `0.0.0-test.1`), kod 0, brak wpisu `start` z tym `pid` w logu | — |
| Wersja przy działającej MediaStation | mutex zajęty | to samo, kod 0 (mutex nie jest brany) | — |
| Nadmiarowy argument | `--version x`, `--smoke --version`, `--version --supervise` | `InvalidArguments` (2) z wpisem `invalidArguments`, jak dziś; `--smoke --version` i `--version --supervise` z powodem „tryb podano więcej niż raz” | — |
| Paczka | `package.ps1 -Version 1.2.3-rc.1` | `MediaStation-1.2.3-rc.1-win-x64.zip` i `MediaStation-1.2.3-rc.1-win-x64.zip.sha256`; ostatnia linia wyjścia to ścieżka zipu | stary zip i `.sha256` usunięte przed zapisem; oba pisane pod nazwą `.partial` i zmieniane na końcu |
| Format `.sha256` | — | jedna linia `<64 małe hex><2 spacje><nazwa zipu>\n`, ASCII, bez BOM, LF (format `sha256sum`) | — |
| Zła wersja exe | `ProductVersion` ≠ `-Version` (np. sufiks `+sha`) | `package.ps1` exit 1 z powodem, bez zipu | — |
| Brak bundle | publish bez `page\runtime.js` | `package.ps1` exit 1 z powodem | — |
| Zły tag | `vfoo`, `v1.2` | krok wersji kończy job kodem 1 przed testami | — |
| Release już jest | ponowny przebieg na tym samym tagu | `gh release create` kończy job błędem; nic nie jest nadpisane | naprawa: autor usuwa release i tag |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Cli/CliArgs.cs` -- czysty parser. Dodaj `VersionFlag = "--version"`, `CliMode.Version` (`LogName` `version`), ramię w `Parse` jak `--supervise` (sam → `Parsed`, więcej → `ExtraArgumentReason`), `VersionFlag` w zbiorze trybów `DuplicateModeReason` (linie 108 i 137). Zaktualizuj komentarz „cztery kształty”.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- dodaj rekord `ReportVersion`; w `Decide` zwróć go zaraz po ramieniu `Supervise`, przed `tryAcquireInstance`. Dodaj `public static bool IsVersionRequest(IReadOnlyList<string> args)` = `CliArgs.Parse(args) is CliParseResult.Parsed { Mode: CliMode.Version }`.
- `src/MediaStation.App/CompositionRoot.cs` -- `Start` (linia 75): pierwsza instrukcja to `if (StartDecision.IsVersionRequest(args))` → wypisz i `app.Shutdown((int)ExitCode.Ok)`, przed `InstallFileReader.Read`. W łańcuchu decyzji (po linii 116) jawne ramię `StartDecision.ReportVersion` z tym samym helperem, żeby nic nie spadło do `StartRun`. Helper: `Console.Out.WriteLine(AppVersion() ?? "unknown")` i `Console.Out.Flush()`. `AppVersion()` (linia 624) bez zmian.
- `tools/package.ps1` -- po publish: `ProductVersion` exe `-ceq $Version` i `page\runtime.js` obecny, inaczej `Stop-Package`; po zipie: `Get-FileHash -Algorithm SHA256`, zapis `.sha256` przez `[IO.File]::WriteAllText` z `UTF8Encoding($false)` pod `.partial` i `Move-Item`. Zaktualizuj `.SYNOPSIS`/`.DESCRIPTION` (zip i `.sha256`, workflow). Ostatnia linia wyjścia zostaje ścieżką zipu (wywołujący na tym polegają).
- `tools/MediaStation.Checks.psm1` -- tylko re-use: `Get-UserLogStartProblems -LogsDir -Since -Pids` (linia 959). Nie zmieniaj modułu.
- `tools/check-install.ps1:398` -- wzór asercji `ProductVersion`.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- wzór testu źródła `CompositionRoot.cs` i `FindRepoRoot()` (linia 316).
- `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs` -- dopisz przypadki.
- `src/MediaStation.App/MediaStation.App.csproj` -- target `BuildWeb` buduje web przed publish; bez zmian.
- `docs/driver-hotfix.md` -- wzór stylu dokumentu po angielsku.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Cli/CliArgs.cs`, `src/MediaStation.Core/Cli/StartDecision.cs` -- `--version` jak w Code Map -- tryb w czystym Core (AD-3).
- [ ] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `tests/MediaStation.Core.Tests/StartDecisionTests.cs` -- przypadki z wierszy „Wersja” i „Nadmiarowy argument”; `Decide(["--version"], () => throw …)` daje `ReportVersion` bez wołania mutexu; `IsVersionRequest` prawda tylko dla `["--version"]` (nie `["--Version"]`, nie `[]`).
- [ ] `src/MediaStation.App/CompositionRoot.cs` -- wczesne wyjście i jawne ramię -- `--version` bez skutków ubocznych.
- [ ] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- test: `IsVersionRequest(` stoi w `Start` przed `InstallFileReader.Read(` -- strażnik kolejności.
- [ ] `tools/package.ps1` -- `.sha256` i dwie asercje jak w Code Map.
- [ ] `tools/check-release-package.ps1` (nowy) -- parametry `-Version`, `-Zip` (opcjonalny; bez niego skrypt sam woła `package.ps1 -Version -OutDir <tmp>` przez `Invoke-ToolScript`), `-SelfTest`. Sprawdza: zip i `<zip>.sha256` są; `.sha256` w formacie z matrycy i zgodny z `Get-FileHash`; wpisy zipu z `/`, bez `\`, z `MediaStation.exe`, `page/runtime.js`, `page/drivers/netflix/manifest.json`, `shell/index.html`; po rozpakowaniu do `<tmp>`: `ProductVersion` = wersja, `FileVersion` parsowane jako `System.Version` ma `Major.Minor.Build` = liczby wersji, `--version` przez `System.Diagnostics.Process` (`RedirectStandardOutput`, limit 30 s, proces zabity po limicie) daje kod 0 i stdout = wersja po `Trim()`; `Get-UserLogStartProblems` na `%LOCALAPPDATA%\MediaStation\logs` z jego `pid` bez problemów. Kody: 0 PASS, 1 FAIL, 2 could not run (brak `dotnet` albo zipu przy `-Zip`). `<tmp>` = `$env:TEMP\ms-check-release-<ts>-<pid>`, usuwany w `finally`. `-SelfTest` bez aplikacji: helpery `.sha256` (dobry, wielkie hex, zła nazwa, dwie linie, BOM, CRLF, pusty) i listy wpisów (komplet, brak `page/runtime.js`, `\` w nazwie) na danych syntetycznych. Wyjście `PASS`/`FAIL` per przypadek i `VERDICT`. Bez preflightu foreground: `--version` nie bierze mutexu ani foreground.
- [ ] `.github/workflows/release.yml` (nowy) -- kroki w tej kolejności: checkout; wersja z tagu (`id: version`, wynik do `$env:GITHUB_OUTPUT`); setup-dotnet; setup-node; testy Core; testy web; `./tools/package.ps1 -Version $env:VERSION -OutDir artifacts`; `./tools/check-release-package.ps1 -Version $env:VERSION -Zip "artifacts/MediaStation-$env:VERSION-win-x64.zip"`; publikacja `gh release create $env:GITHUB_REF_NAME "artifacts/MediaStation-$env:VERSION-win-x64.zip" "artifacts/MediaStation-$env:VERSION-win-x64.zip.sha256" --verify-tag --title "MediaStation $env:VERSION" --generate-notes` plus `--prerelease` przy `-` w wersji. `on: push: tags: ['v*']` i nic więcej; `runs-on: windows-latest`; `defaults.run.shell: pwsh`; `timeout-minutes: 60`.
- [ ] `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` (nowy) + `YamlDotNet` (najnowsza stabilna, `dotnet add … package YamlDotNet`) w `MediaStation.Core.Tests.csproj` -- parsuje workflow przez `YamlStream` (klucz `on` zostaje tekstem) i sprawdza: wyzwalacz to tylko `push.tags == ["v*"]`; jeden job na `windows-*`; `permissions.contents == write`; akcje `uses` tylko z trzech dozwolonych; indeksy kroków: wersja < `dotnet test` < `npm test` < `tools/package.ps1` < `tools/check-release-package.ps1` < jedyny krok z `gh release`, który jest ostatni i ma obie ścieżki assetów (`.zip"` i `.zip.sha256"`); żaden `run` nie zawiera `${{`; brak `secrets.`. Drugi test: w `tools/` nie ma `package-release.ps1`, a workflow woła `tools/package.ps1` -- jeden skrypt pakowania.
- [ ] `docs/release.md` (nowy, po angielsku) -- jak wydać (tag `v<semver>`, push, prerelease przy sufiksie), co robi workflow, `.sha256` (format), lokalne odtworzenie (`tools/package.ps1`, `tools/check-release-package.ps1`), odczyt wersji (`(& MediaStation.exe --version | Out-String).Trim()` albo `ProductVersion`; w konsoli bez przekierowania nic się nie pokaże, bo to `WinExe`), usunięcie testowego release (`gh release delete v0.0.0-test.1 --cleanup-tag`).

**Acceptance Criteria:**
- Given paczka zbudowana przez `tools/package.ps1 -Version 0.0.0-test.1`, when uruchamiam `tools/check-release-package.ps1 -Version 0.0.0-test.1`, then `VERDICT PASS` i exit 0 (zip, `.sha256` = `Get-FileHash`, `page/` z bundle, `--version` = `0.0.0-test.1`).
- Given `.github/workflows/release.yml`, when biegnie `actionlint` (pobrany do katalogu tymczasowego) i `dotnet test`, then actionlint exit 0 bez uwag, a `ReleaseWorkflowTests` przechodzą.
- Given MediaStation użytkownika działa albo nie działa (stan maszyny bez zmian), when kontrola uruchamia `--version` z paczki, then kod 0, stdout = wersja i brak wpisu `start` z tym `pid` w logu użytkownika.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

- Dla wpisu 13 (Updater): nazwa assetu sumy to `<nazwa zipu>.sha256`, a pierwsze 64 znaki to małe hex. Własna wersja to `AssemblyInformationalVersion` (bez sufiksu `+sha` w paczce). Prerelease nie jest w `releases/latest`.
- `FileVersion` Win32 jest liczbowe, więc dla `0.0.0-test.1` ma `0.0.0.0`; wersję z tagu niesie `ProductVersion` (= `InformationalVersion`).
- Wczesne wyjście `--version` w App, a nie w `Decide`, bo `Decide` biegnie po `install.json` i wpisie `start`; jawne ramię `ReportVersion` w łańcuchu zostaje, żeby nowy tryb nie spadł do `StartRun`.

## Verification

**Commands:**
- `dotnet test` -- expected: wszystko zielone; porażki prawdziwego Notepada tylko w `ForegroundTextSinkNotepadTests` zapisane, nie blokują.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest` oraz `pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest` -- expected: exit 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-test.1 -OutDir $env:TEMP\ms-pkg-11.10` -- expected: exit 0, zip i `.sha256` obecne, `(Get-FileHash <zip>).Hash.ToLower()` = pierwsze 64 znaki `.sha256`; potem usuń `$env:TEMP\ms-pkg-11.10`.
- actionlint: `gh release download --repo rhysd/actionlint --pattern '*_windows_amd64.zip' --pattern '*_checksums.txt' --dir <nowy katalog w $env:TEMP>`, sprawdź SHA256 zipu z `checksums.txt`, rozpakuj i uruchom `<dir>\actionlint.exe .github/workflows/release.yml` z katalogu repo -- expected: exit 0, bez wyjścia; potem usuń katalog.
- Merge checks (zmiana `tools/*.ps1`): `tools/check-checks-module.ps1` i `tools/check-run-entries.ps1` w PowerShell 5.1 i w pwsh 7 -- expected: każde exit 0.
- `git status --short` -- expected: brak `artifacts/` i plików tymczasowych.

**E2E (fp-e2e stage):**
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1` oraz to samo w `pwsh -NoProfile -File` -- expected: `VERDICT PASS`, exit 0 (publish, zip, `.sha256`, `page/`, `--version`, brak wpisu `start` w logu użytkownika).
- `$p = Start-Process -FilePath <rozpakowany>\MediaStation.exe -ArgumentList '--version' -RedirectStandardOutput <plik> -Wait -PassThru` -- expected: `$p.ExitCode` 0, plik ma jedną linię `0.0.0-test.1`.
- Nie dotyczy (decyzja Build leada, 2026-11-26): push tagu `v0.0.0-test.1` i `gh release view` z `verify` wpisu. Powód: tag `v<semver>` publikuje GitHub Release i to decyzja użytkownika (AGENTS.md, „Decisions”). Idzie do zbiorczego odbioru na UM760.

## Auto Run Result

- 2026-11-26, Plan 11.10, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series): `bmad-build-auto` z `Halt after planning.`; plan przeszedł bramkę READY FOR DEVELOPMENT, status `ready-for-dev`.
- Decyzje (auto) 2026-11-26: jeden skrypt pakowania to dalej `tools/package.ps1` (bez zmiany nazwy); prerelease przy tagu z sufiksem; w workflow tylko `MediaStation.Core.Tests`; test kształtu workflow w xunit z YamlDotNet; publikacja przez `gh` bez akcji zewnętrznych.
- Nie dotyczy: push tagu `v0.0.0-test.1` i `gh release view` (decyzja użytkownika, zbiorczy odbiór na UM760).
