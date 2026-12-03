---
title: 'Reality check: aktualizacja spine po epic-bramka-i-ci (AD-13 release, AD-18, AD-19, AD-20, AD-22, Deferred, otwarte pytanie) i trzy ADR w tools/'
target: ../architecture-mediastation.md
scope: 'git diff spine z 2026-12-03 (AD-13 punkt release, AD-18 wiersze L4 i L5 oraz punkt -SelfTest, AD-19 CDP i Przeglądarka L3, AD-20 cały, AD-22 test mapy, R8, Deferred, otwarte pytanie „Pierwszy bieg ci.yml”); tools/adr-gate-fails-on-any-skipped-test-including-explicit.md; tools/adr-gate-nodesktop-skips-headless-edge-cases.md; tools/adr-release-tests-in-default-configuration.md'
context: [tools/run-gates.ps1, tools/run-all-check-selftests.ps1, tools/check-checks-module.ps1, tools/package.ps1, tools/MediaStation.Checks.psm1, .github/workflows/ci.yml, .github/workflows/release.yml, src/MediaStation.App/MediaStation.App.csproj, web/package.json, global.json, tests/MediaStation.Core.Tests/RunGatesSelfTestTests.cs, tests/MediaStation.Core.Tests/CheckInventoryTests.cs, tests/MediaStation.Core.Tests/CiWorkflowTests.cs, tests/MediaStation.Core.Tests/DesktopTraitGuardTests.cs, _bmad/custom/fp-lead-core.toml, _bmad-output/initiative-mediastation-mvp/deferred-work.md, '%TEMP%\mediastation-briefs\retro2-gate.log', '%TEMP%\mediastation-briefs\retro2-gate\']
date: '2026-12-03'
lens: 'Reality check: każda decyzja sprawdzona w sieci albo w projekcie, a nie przyjęta z pamięci modelu (wersje akcji i narzędzi, zachowanie GitHub Actions, fakty o kodzie i liczby)'
---

# Reality check: bramka i CI po epic-bramka-i-ci

Maszyna: ran on ALDER (`ALDER`, płyta `B760 Pro RS/D4`, model `B760 Pro RS/D4`). Recenzja tylko czyta repo. Nie uruchamiała MediaStation, Edge, żadnego `tools/check-*` ani pełnej bramki. Uruchomiła tylko `pwsh -File tools/run-all-check-selftests.ps1 -List` oraz jedną sondę xUnit w świeżym folderze w `%TEMP%` (poza repo, usunięta po biegu). Źródła sieciowe pobrane 2026-12-03.

## Werdykt

Fakty o kodzie, liczby i wersje akcji są prawdziwe i sprawdzone, ale reguła CI o `concurrency` (AD-20, „Zmiany CI po pierwszym biegu na GitHubie”) opiera się na złym modelu zdarzeń GitHuba i daje ticketowi zgodę na zmianę, która złamie regułę „każdy commit na `master` ma pełny bieg”, a nie naprawi DW-417.

## Co się zgadza (sprawdzone)

| Twierdzenie | Dowód |
|---|---|
| `actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/setup-node@v7` to bieżące wersje główne | checkout: v7.0.1 „Latest” (20 lipca 2026), https://github.com/actions/checkout/releases; setup-dotnet: v6.1.0 „Latest” (3 listopada 2026), https://github.com/actions/setup-dotnet/releases; setup-node: v7.2.0 „Latest” (2 grudnia 2026), https://github.com/actions/setup-node/releases. Wszystkie trzy mają `runs.using: node24`. `global-json-file` i `cache: npm` to dalej wejścia tych akcji (`action.yml`). |
| `actions/upload-artifact` ma `retention-days` (do 7 dni dozwolone) | v7.0.2 „Latest” (7 października 2026). README: „The retention period must be between 1 and 90 inclusive”, https://github.com/actions/upload-artifact |
| `if: failure()` istnieje | „`failure()` Returns `true` when any previous step of a job fails”, https://docs.github.com/en/actions/reference/workflows-and-actions/expressions |
| `windows-latest` to darmowy standardowy runner dla repo publicznego | „Use of the standard GitHub-hosted runners is free and unlimited on public repositories”, https://docs.github.com/en/actions/reference/runners/github-hosted-runners. `gh repo view`: `visibility: PUBLIC`. `windows-latest` = obraz Windows2025-VS2026. |
| `push` z samym `branches` nie biegnie dla tagów | „the workflow won't run for events affecting the undefined Git ref”, https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax |
| Edge jest w obrazie runnera | Windows2025-VS2026: „Microsoft Edge 158.0.4370.33”, https://github.com/actions/runner-images/blob/main/images/windows/Windows2025-VS2026-Readme.md. ALDER: 158.0.4370.45. Ta sama wersja główna, więc czerwień DW-409 prawdopodobnie wystąpi także w CI. To wspiera wyjątek przejściowy z ADR `-NoDesktop`. |
| xUnit v3 przez MTP zapisuje niewykonany `Explicit` jako `NotRunnable`, a pominięcie jako `NotExecuted`; `dotnet test` daje kod 0 przy pominięciach | Sonda na ALDER: `xunit.v3` 4.0.2, SDK 10.0.402, MTP, `--filter "Category!=Desktop" --report-xunit-trx`. Wynik: `Passes => Passed`, `ExplicitOne => NotRunnable`, `StaticSkip => NotExecuted`, `DynamicSkip => NotExecuted` (`Assert.Skip`), klasa `Desktop` poza biegiem, kod wyjścia 0. Zgodne z notą xUnit 0.4.0-pre.20 (not-run „correctly categorized as notRunnable”), https://xunit.net/releases/v3/0.4.0-pre.20 |
| Mapowanie TRX w bramce | `tools/run-gates.ps1:206-210`: `Passed` = passed; `NotExecuted`, `NotRunnable` = skipped; każdy inny wynik = failed. `switch` i `-in` w PowerShell nie zależą od wielkości liter. Element `ResultSummary outcome="Completed"` nie jest liczony, bo skrypt czyta tylko `UnitTestResult`. |
| Liczby | 25 checków z `-SelfTest` (`run-all-check-selftests.ps1 -List`); 23 przypadki self-testu bramki (30 wierszy `Name =` minus 7 kroków, `run-gates.ps1:103-111`, `:546-560`); 7 czystych checków i 14 kroków (`run-gates.ps1:115-123`); 15 przypadków `-NoDesktop` = 8 pulpitu + 7 Edge (`check-checks-module.ps1:149-154`); `desktopExcluded=110` i `CHECKS runs=14 failed=0 desktopExcluded=30` (`retro2-gate.log`); 10 klas `Desktop` w `MediaStation.App.Tests`; 4 wpisy `DesktopTraitExceptions`; 3 pozycje `LiveOnly` (`CheckInventoryTests.cs:17`); 15 plików z `ClientWebSocket`. |
| Czas bramki 16,4 min | Suma kroków `retro2-gate.log`: 982,8 s; `dotnet-test` 159,8 s; `selftests` 426,6 s; czyste testy 369,6 s. |
| Domyślne limity | `-StepTimeoutMinutes 60`, `-MutexWaitMinutes 120` (`run-gates.ps1:85-87`); po limicie `Stop-OwnTree` zatrzymuje drzewo procesów (`:172`). |
| `release.yml` woła bramkę tylko z `-Ref`; `package.ps1` publikuje `Release` | `release.yml` krok „Run the gate”; `tools/package.ps1:63`. Przed `94dfe47` krok testów miał `-c Release` tylko dla Core (`git show 94dfe47^:.github/workflows/release.yml:50`). |
| Jedyna różnica konfiguracji w źródłach `src/` | Brak `#if DEBUG` i `Debug.Assert` w `src/`. Jedyny warunek na `Configuration` to `MediaStationShellFromDevServer` (`MediaStation.App.csproj:72`) ze stałą `SHELL_DEV_SERVER` (`ShellOrigin.cs`, `ShellWindow.xaml.cs`). `DebugCrashSchedule` zależy od zmiennej środowiska, nie od konfiguracji. |
| `RunGatesSelfTestTests` w `pwsh`, bez cechy `Desktop` | `RunGatesSelfTestTests.cs:23` (`new ProcessStartInfo("pwsh")`), `MinimumCases = 23`, limit 15 min. |
| Node 24 to dalej LTS | https://nodejs.org/en/about/previous-releases: v24 „LTS”, v26 „LTS”. |

## Ustalenia

### Krytyczne

Brak.

### Wysokie

**H1. Reguła `concurrency` w AD-20 nie pasuje do zdarzeń GitHuba.**

- Twierdzenie (AD-20, „Zmiany CI po pierwszym biegu na GitHubie”, i Update DW-417): „każdy commit na `master` i każdy PR ma jeden pełny bieg bramki. `ci.yml` może dostać `concurrency` z `cancel-in-progress` albo węższy `push` (DW-417, DW-413)”. Ticket może to zrobić „bez nowej decyzji architektury”.
- Dowód:
  1. `push` biegnie raz na push, na commicie szczytowym: `GITHUB_SHA` = „Tip commit pushed to the ref” (https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows). Dziś `master` jest 123 commity przed `origin/master` (`git status -sb`). Żadne ustawienie nie da „każdemu commitowi” biegu.
  2. W grupie `concurrency` domyślny `queue: single` anuluje bieg czekający, a `cancel-in-progress: true` anuluje także bieg trwający (https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/control-workflow-concurrency). Grupa z przykładu dokumentacji, `${{ github.workflow }}-${{ github.ref }}`, na `master` anuluje bieg wcześniejszego pushu. To łamie regułę „pełny bieg na `master`”.
  3. Bieg `push` i bieg `pull_request` dla jednego commita mają inne `GITHUB_REF` (`refs/heads/<gałąź>` i `refs/pull/<n>/merge`) i inne `GITHUB_SHA` (commit gałęzi i commit scalenia testowego). Grupa po `github.ref` nigdy ich nie łączy, więc nie usuwa podwójnego biegu z DW-417. Grupa, która je łączy (np. `github.head_ref || github.ref_name`), anuluje jeden z dwóch biegów, a one testują różne drzewa.
  4. Repo miało jeden PR w całej historii (`gh pr list --state all`: 2026-10-16). Zwykła ścieżka to push `master`.
- Poprawka: zmienić tekst na „każdy push na `master` (commit szczytowy) i każda aktualizacja PR ma jeden pełny bieg”. Napisać, że DW-417 naprawia tylko węższy `push` (`branches: [master]` plus `pull_request`). `concurrency` dozwolić tylko dla biegów PR, np. `group: ci-${{ github.event.pull_request.number || github.run_id }}` i `cancel-in-progress: ${{ github.event_name == 'pull_request' }}`. Na `master` żadnej wspólnej grupy (albo `queue: max`). `CiWorkflowTests` sprawdza klucz grupy i warunek `cancel-in-progress`, a nie tylko obecność słowa.

### Średnie

**M1. Wzorzec `fetch-interceptor-live*` obejmuje 6, a nie 7 przypadków Edge headless.**

- Twierdzenie (AD-18 wiersz L4, AD-20 „`-NoDesktop`”, tytuł i treść ADR `adr-gate-nodesktop-skips-headless-edge-cases.md`): „przypadki Edge headless `fetch-interceptor-live*` (dziś 7)”.
- Dowód: `check-checks-module.ps1:149-154`. Siódmy przypadek to `fetch-interceptor-body-file-is-an-optional-parameter` (`:1397`). Leży w bloku Edge, ale nie pasuje do wzorca. `retro2-gate\check-checks-module-7.log`, linie 10-16, pokazuje te 7 nazw.
- Skutek: epika mapy, która rozdzieli listę według wzorca ze spine, da temu przypadkowi pozycję `desktop:`. ADR chce tego uniknąć, a usunięte `id` mapy nie wraca.
- Poprawka: w spine i w ADR nazwać 7 przypadków jawnie albo pisać „przypadki bloku Edge (`fetch-interceptor-live*` i `fetch-interceptor-body-file-is-an-optional-parameter`)”. Lepiej: epika powrotu (DW-409) zmienia nazwę na `fetch-interceptor-live-body-file-is-an-optional-parameter`, zanim mapa nada `id`.

**M2. ADR konfiguracji pomija różnicę w ścieżce buildu: bramka nigdy nie uruchamia `vite build shell`.**

- Twierdzenie (AD-20 „Konfiguracja”, ADR `adr-release-tests-in-default-configuration.md`): „Jedyna różnica zachowania między konfiguracjami to źródło shella”; „błąd kompilacji `Release` zatrzymuje wydanie przed publikacją”.
- Dowód: `MediaStation.App.csproj:98` (Debug: `npm run typecheck`) i `:100` (inne konfiguracje: `npm run build:shell`); `web/package.json:16` (`"build:shell": "npm run typecheck && vite build shell"`). Kroki bramki (`run-gates.ps1:103-111`) nie mają `build:shell`. Twierdzenie o źródłach jest prawdziwe, a zdanie o zatrzymaniu wydania też. Ale zielony `ci.yml` i zielony `merge_checks` nie mówią nic o produkcyjnym buildzie shella. Pierwszy bieg `vite build shell` po zmianie to krok „Package” w `release.yml` po tagu. Do tego `Release` ma `Optimize=true` (inne czasy i krótsze życie zmiennych lokalnych dla GC); testy czułe na czas (DW-414, DW-415, DW-420) biegną tylko w Debug.
- Poprawka: w ADR i w AD-20 napisać „jedyna różnica w źródłach i w warunkach MSBuild” i wymienić skutek: Debug robi `typecheck`, a `Release` robi `vite build shell`, którego bramka nie uruchamia. Dodać do bramki krok `npm-build-shell` (`npm run build:shell` w `web/`, kilka sekund na ALDER) albo zapisać `(auto)`, że błąd builda shella wykrywa dopiero wydanie. Wspomnieć `Optimize` jako znaną różnicę kodu wynikowego.

**M3. Zdanie o DW-418 opisuje stan docelowy jako dzisiejszy.**

- Twierdzenie (AD-20 „Raport bramki”): „Liczby pochodzą tylko z plików tego biegu: folder, którego skrypt nie wyczyści, daje FAIL kroku, albo bieg pisze do świeżego podfolderu (DW-418)”.
- Dowód: `run-gates.ps1:93` (`$ErrorActionPreference = 'Continue'`), `:653-654` (`Remove-Item ... -Force` bez sprawdzenia wyniku), `:198` (`Get-TrxCounts` czyta TRX rekursywnie). DW-418 ma `status: open`. Dziś zablokowany stary plik zostaje i wchodzi do liczb.
- Poprawka: dopisać „od poprawki DW-418; dziś nie”, tak jak zdanie o DW-419 („dziś test sprawdza tylko nazwę”).

**M4. Otwarte pytanie o pierwszy bieg `ci.yml` ma za wąski zakres i pomija dane, które już są.**

- Twierdzenie: niezmierzone są „czas bramki na runnerze, wynik 4 klas z listy wyjątków strażnika (DW-411) i `RunGatesSelfTestTests` na `windows-latest`”.
- Dowód:
  1. Na runnerze nigdy nie biegło 14 kroków czystych checków ani 50 biegów self-testów w Windows PowerShell 5.1 i 7. README obrazu Windows2025-VS2026 nie wymienia Windows PowerShell 5.1 (wymienia „PowerShell 7.6.10”). ALDER ma pwsh 7.7.0. Brak hosta to FAIL kroku (`run-gates.ps1:23-24`).
  2. Dane o runnerze już są: bieg `release.yml` dla `v0.2.0` (run 46969719975, 2026-12-02, `windows-latest`): „Test Core” (build i testy Core w `Release`) 3:00 min, „Test web” (`npm ci`, `contracts`, `typecheck`, `test`) 1:47 min, cały job 6:35 min. Na ALDER `dotnet-test` obu projektów to 160 s, a kroki npm razem ok. 25 s.
  3. Następny tag `v*` to pierwszy bieg całej bramki w `release.yml` (job z limitem 60 min). Gdy tag przyjdzie przed U1, pierwszy pomiar bramki na runnerze to bieg wydania.
- Poprawka: dopisać do pytania host 5.1 na runnerze, czyste checki i self-testy oraz wersję pwsh. Zapisać czasy biegu `v0.2.0` jako pierwszy punkt danych. Dopisać warunek: push `master` i zielony `ci.yml` (U1) przed następnym tagiem `v*`.

### Niskie

**L1. Self-test bramki biegnie w `merge_checks` dwa razy w `pwsh`.**

- Twierdzenie (AD-20 „Self-testy”): „W `merge_checks` biegnie raz w każdej edycji”.
- Dowód: `fp-lead-core.toml:52` (bramka, w niej `dotnet-test`, w nim `RunGatesSelfTestTests` w `pwsh`) i `:53` (osobno `-SelfTest` w 5.1 i w `pwsh`). Bieg w `pwsh` to ok. 1,5 min dwa razy.
- Poprawka: napisać „w 5.1 raz, w `pwsh` dwa razy (raz przez `RunGatesSelfTestTests`)” albo usunąć bieg `pwsh` z `merge_checks[1]`.

**L2. Powrót przypadków Edge do bramki ma drugą ścieżkę cichego `SKIP`.**

- Twierdzenie (AD-19, AD-20, ADR `-NoDesktop`): po powrocie „brak `msedge.exe` to FAIL”, a linia `SKIP fetch-interceptor-live: msedge.exe not found` znika.
- Dowód: `check-checks-module.ps1:1327` (stały port 9228) i `:1331` (`SKIP fetch-interceptor-live: port 9228 is busy`). Bramka nie liczy tej linii. AD-19 dla L3 wymaga `--remote-debugging-port=0` i pliku `DevToolsActivePort`.
- Poprawka: warunek powrotu w ADR i w AD-20 obejmuje także zajęty port: port 0 z `DevToolsActivePort` (AD-19) albo FAIL przy zajętym porcie.

**L3. Cache npm w `release.yml` i przypięcie akcji tagiem.**

- Dowód: `release.yml` ma `permissions: contents: write` i `cache: npm`. README `setup-node`: „For workflows with elevated privileges or access to sensitive information, we recommend disabling automatic caching for npm” (https://github.com/actions/setup-node). Akcje są przypięte tagiem głównym; ustawienie repo: `sha_pinning_required: false` (`gh api .../actions/permissions`). Ryzyko jest małe: to akcje `actions/*`, `npm ci` sprawdza `integrity` z lockfile, a cache piszą tylko biegi z prawem pushu. Fixture testu `CiWorkflowTests.cs:169` używa `actions/upload-artifact@v4`.
- Poprawka: w `release.yml` usunąć `cache: npm` albo zapisać `(auto)`, że ryzyko jest przyjęte. Gdy przyjdzie artefakt (DW-416), użyć `actions/upload-artifact@v7` i przypiąć wersję w `CiWorkflowTests`.

**L4. Ścieżka artefaktu: domyślny `-LogDir` leży w `%TEMP%` runnera.**

- Dowód: workflowy przekazują tylko `-Ref`, więc `-LogDir` to `%TEMP%\mediastation-briefs\ci-gate\` (`run-gates.ps1:59`). To nie jest `runner.temp` ani workspace. `upload-artifact` przyjmuje ścieżki bezwzględne i kontekst `${{ env.X }}`, ale kontekst `env` ma tylko zmienne zdefiniowane w workflow, a nie `%TEMP%` procesu. Według mojej wiedzy (dokumentacja nie mówi tego wprost) krok `if: failure()` nie biegnie, gdy GitHub anuluje job (limit joba, `cancel-in-progress`); reguła AD-20 „limit joba > czas bramki + limit kroku” to łagodzi.
- Poprawka: ticket DW-416 zapisuje ścieżkę `-LogDir` do `$GITHUB_OUTPUT` i podaje ją do `path:` przez `steps.<id>.outputs`, z `if: failure()` i `retention-days: 7`.

**L5. Czas 16,4 min zmierzono w hoście Windows PowerShell 5.1.**

- Dowód: brief `retro-bramka-2-brief.md` uruchamia `powershell -NoProfile ... run-gates.ps1 -Ref retro2`. `merge_checks` i workflowy wołają bramkę w `pwsh`. Krok `selftests` biegnie w hoście skryptu (`run-gates.ps1:17-18`).
- Poprawka: w AD-20 „Czas bramki” dopisać host („bieg w 5.1”) albo powtórzyć pomiar w `pwsh` przy następnym biegu bramki.

**L6. SDK w CI może być inne niż na ALDER.**

- Dowód: `global.json`: `10.0.402`, `rollForward: latestFeature`. README `setup-dotnet`: przy `latest*` akcja instaluje najwyższe pasujące SDK, a `check-latest` ma domyślnie `true`. Obraz runnera ma już 10.0.404. Bieg `v0.2.0`: „Set up .NET” 3 s.
- Poprawka: brak zmiany reguły. Bramka może logować `dotnet --version` obok wersji Edge, żeby różnica była widoczna w raporcie.
