---
title: 'Build `rc` sprawdza prawdziwy `config\` urządzenia bez uruchamiania aplikacji (`--check-config`)'
type: feature
ticket: '34'
created: '2026-12-05'
status: built
baseline_revision: '8517fb852d0ab31c025cd17693cc3e0767bd4a40'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Problem:** Reguła P7 strategii wydań (a1) wymaga, żeby build `rc` przeczytał prawdziwy `config\` urządzenia bez błędu przed tagiem stabilnym. Config jest czytany ściśle (pole wyciętej funkcji = „nieznane pole”), a żaden tryb exe nie sprawdza configu z wybranego katalogu bez UI: `--smoke` bierze mutex, pisze log i startuje przeglądarkę, a `ConfigValidation` nie ma wejścia z CLI.

**Approach:** Nowy tryb `MediaStation.exe --check-config [<katalog>]`: bez UI, bez mutexu, bez logu, jak `--version`. Czyta trzy pliki przez `ConfigFileReader`, waliduje je `ConfigValidation.Validate`, pisze wynik na stdout i kończy się kodem `0` (`Ok`) albo `6` (`ConfigInvalid`). Logika leży w funkcjach wołanych w teście bez procesu; `CompositionRoot` tylko je wywołuje.

## Boundaries & Constraints

**Always:**
- Ścieżki zmian: `src/MediaStation.Core/Cli/`, `src/MediaStation.App/` (odczyt configu, `CompositionRoot`), `tests/`, `docs/release.md` (tylko linie kroku P7 i nowa sekcja), pliki biletu.
- Błędy na stdout są dokładnie te z `ConfigValidation.Validate(...).Errors`, w tej samej kolejności (apps → input → settings), po jednej linii na błąd.
- Tryb nie bierze mutexu instancji, nie tworzy `JsonLinesLog`, nie rejestruje logowania cyklu życia, nie otwiera okna, WebView2, przeglądarki ani InputHub. Działa przy chodzącej aplikacji.
- Tryb niczego nie zapisuje: ani w sprawdzanym katalogu, ani w katalogu danych.
- Kod i komentarze po angielsku; tekst wyjścia trybu po angielsku, a `reason` błędu bez zmian z `ConfigValidation` (po polsku).
- Testy .NET: `dotnet test --filter "Category!=Desktop"`.

**Never:**
- Nie zmieniać `ConfigValidation`, `ConfigPreflight`, schematów configu, wartości `ExitCode` (nowej wartości też nie dodawać), trybów `--smoke`, `--version`, zwykłego startu ani supervisora.
- Nie czytać prawdziwego `config\` urządzenia ani `%LOCALAPPDATA%\MediaStation\config` na tej maszynie; testy działają tylko na fixturach i katalogach w `%TEMP%`.
- Nie uruchamiać exe z prawdziwym configiem, aplikacji, Edge ani żywego checku `tools/check-*`.
- Nie edytować architektury (AD-13), UX, specyfikacji, `.nimbalyst/trackers/*`. Bez automatycznego uruchamiania sprawdzenia przez Updater albo supervisor, bez `release-manifest`.
- Nowy wpis `deferred-work.md` tylko z identyfikatorem `DW-NEW-backlog-34-<k>`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Parser, bez katalogu | `["--check-config"]` | `Parsed(CheckConfig(null))`, `LogName` = `checkConfig` | — |
| Parser, z katalogiem | `["--check-config", @"C:\x\config"]` | `Parsed(CheckConfig(@"C:\x\config"))` | — |
| Parser, zły katalog | katalog `""`, `" "`, `"-x"` | `Invalid("--check-config needs a path to a config folder")` | kod 2 przez `StartDecision` |
| Parser, flaga trybu jako katalog | `--check-config --version` (i `--smoke`, `--supervise`, `--apply-version`, `--calibrate-input`, `--check-config`) | `Invalid` z powodem `tryb podano więcej niż raz` | kod 2 |
| Parser, nadmiar | `--check-config C:\x y` | `Invalid("nadmiarowy argument: y")` | kod 2 |
| Parser, inny tryb + flaga | `--smoke netflix --check-config`, `--apply-version C:\v --check-config`, `--version --check-config` | `Invalid` z powodem `tryb podano więcej niż raz` | kod 2 |
| Poprawny config | katalog z kopią `tools/samples/config/*.json` | kod 0; stdout dokładnie 1 linia `config ok: <pełna ścieżka katalogu>` | — |
| Jeden błędny plik | kopia próbek, jeden plik podmieniony plikiem z `invalid/` (każdy z 5) | kod 6; stdout dokładnie 1 linia `<plik>: <ścieżka JSON>: <powód>` równa jedynemu błędowi `Validate` | — |
| P6: nieznane pole | `settings.json` = `invalid/settings-unknown-field.json` | kod 6; linia `settings.json: $.x: nieznane pole „x”` | — |
| Brak pliku | kopia próbek bez `input.json` | kod 6; linia `input.json: brak pliku` (bez ścieżki JSON) | — |
| Niepoprawny JSON | `apps.json` = `{` | kod 6; linia z `apps.json`, ścieżką (gdy jest) i `nieczytelny JSON (...)` | — |
| Brak katalogu | katalog nie istnieje | kod 6; trzy linie `<plik>: brak pliku` | — |
| Bez katalogu, poprawny katalog danych | seam rozwiązania zwraca `Resolved(<root w %TEMP%>)`, w `<root>\config` poprawne próbki | kod 0; czyta `<root>\config` (ten sam katalog co `DataPaths.Config` zwykłego startu) | — |
| Bez katalogu, zły `install.json` | seam zwraca `Invalid(<powód>)` | kod 10 (`InstallInvalid`); stdout 1 linia `install.json: <powód>`; żaden plik configu nie jest czytany | — |
| Z katalogiem | dowolny katalog | seam rozwiązania katalogu danych nie jest wołany (`install.json` nie jest czytany) | — |
| Tylko odczyt | dowolny przypadek powyżej | lista plików, rozmiary i czasy zapisu w katalogu bez zmian | — |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Cli/CliArgs.cs` -- parser. Dodać `CliMode.CheckConfig(string? Directory)` (`LogName` `checkConfig`), stałą `CheckConfigFlag = "--check-config"`, gałąź parsera wzorowaną na `--apply-version` (l. 166–187) i `CheckConfigFlag` do każdej listy flag trybów: l. 174, 204, 233. Uzupełnić `<summary>` klasy i `LogName`.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- dodać ramię decyzji `CheckConfig(string? Directory)` przed `tryAcquireInstance()` (jak `ReportVersion`, l. 90–93) i metodę wzorowaną na `IsVersionRequest` (l. 118–123), która zwraca katalog trybu albo mówi, że to nie ten tryb. `DisablesWindowGhosting` zostaje bez zmian (zwraca `false` dla nowego trybu).
- `src/MediaStation.Core/Cli/ConfigCheck.cs` (nowy) -- czysta funkcja Core (AD-3, bez I/O): ze stanów plików (`IReadOnlyDictionary<string, ConfigFileState>`) i nazwy katalogu daje raport: `ExitCode` (`Ok` albo `ConfigInvalid`) i listę linii. Woła `ConfigValidation.Validate` bez zmian; format linii: patrz Design Notes.
- `src/MediaStation.App/Config/CheckConfigMode.cs` (nowy) -- I/O trybu: wybiera katalog, czyta pliki `ConfigFileReader.ReadAll(dir, ConfigPreflight.RequiredFiles)`, woła `ConfigCheck`, pisze linie do podanego `TextWriter`, zwraca `ExitCode`. Seamy: katalog (`string?`), rozwiązanie katalogu danych (`Func<DataRootResolution>`, wołane tylko bez katalogu), `TextWriter`. Bez WPF, bez logu.
- `src/MediaStation.App/Config/ConfigFileReader.cs` -- użyć bez zmian; nie ma zapisu.
- `src/MediaStation.App/DataPaths.cs` -- użyć `new DataPaths(root).Config` jako katalogu bez argumentu; to jedyne źródło nazwy `config`.
- `src/MediaStation.Core/Install/DataRootResolution.cs`, `src/MediaStation.App/Config/InstallFileReader.cs` -- użyć bez zmian (to samo rozwiązanie co `CompositionRoot.Start`, l. 94–95).
- `src/MediaStation.App/CompositionRoot.cs` -- w `Start` dodać gałąź trybu tuż po bloku `--version` (l. 85–89), przed `InstallFileReader.Read(` zwykłego startu. Gałąź woła `CheckConfigMode`, opróżnia `Console.Out` i kończy `app.Shutdown((int)code); return;`, jak `ReportVersion` (l. 784–789). Bez `JsonLinesLog`, `SingleInstance`, `log.`, `AttachStopLogging`, `AttachLifecycleLogging`. Dodać ramię `StartDecision.CheckConfig` po `Decide` (nieosiągalne, jak l. 125–130), żeby tryb nie spadł do `StartRun`.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- tylko komentarze: `ConfigInvalid` (l. 31–34) wymienia `--check-config`, `InstallInvalid` (l. 56–60) wymienia `--check-config` bez katalogu; `<summary>` typu wymienia nowy tryb. Wartości bez zmian (`ExitCodeTests` je przypina).
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- dolinkować `src/MediaStation.App/Config/CheckConfigMode.cs`, `Config/ConfigFileReader.cs` i `DataPaths.cs` (wzór: `<Compile Include=... Link="App\...">`, jak `SmokeMode.cs`).
- `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `StartDecisionTests.cs` -- wzory testów parsera i decyzji (`Apply_version_*`, `Version_decision_never_touches_the_instance_mutex`).
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` l. 291–316 -- `InvalidSamples`: pięć plików `invalid/` z plikiem docelowym, ścieżką i powodem; wzór dla testu fixtur. `RepoRoot()` (l. 1744) szuka `MediaStation.slnx`.
- `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- strażnik kolejności. `The_version_request_is_answered_before_install_json_is_read` (l. 343–368) to wzór testu kryterium 2. `The_data_root_is_resolved_before_the_log...` (l. 239–258) przypina pierwsze wystąpienie `InstallFileReader.Read(` i jedno `SpecialFolder.LocalApplicationData`; nowa gałąź nie może złamać tych reguł (patrz Design Notes, D2).
- `tools/samples/config/` i `tools/samples/config/invalid/` -- fixtury, tylko do odczytu.
- `docs/release.md` -- krok 5, punkt „The configuration check (rule P7)” (l. 145–149), i sekcja „Read the version of an installed app” (l. 252–269) jako wzór nowej sekcji.

## Tasks & Acceptance

**Execution:**
- [x] `src/MediaStation.Core/Cli/CliArgs.cs`, `src/MediaStation.Core/Cli/ConfigCheck.cs`, `src/MediaStation.App/Config/CheckConfigMode.cs` -- zalążek: rekord `CliMode.CheckConfig(string? Directory)`, parser zwraca `Invalid` dla `--check-config`, `ConfigCheck`/`CheckConfigMode` zwraca `ExitCode.Ok` bez sprawdzania; podpisy docelowe -- testy kompilują się i padają na asercji (kryterium 7).
- [x] `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj` -- linki z Code Map -- testy wołają tryb bez procesu.
- [x] `tests/MediaStation.Core.Tests/CliArgsTests.cs`, `tests/MediaStation.Core.Tests/StartDecisionTests.cs` -- testy wierszy „Parser, …” macierzy; decyzja dla `--check-config` i `--check-config <dir>` nie woła delegata mutexu (delegat rzuca wyjątek) i daje ramię `CheckConfig`; błędne kształty dają `Exit` z kodem `InvalidArguments` bez mutexu; metoda rozpoznania trybu jest prawdziwa tylko dla poprawnych kształtów.
- [x] `tests/MediaStation.Core.Tests/CheckConfigModeTests.cs` (nowy) -- testy pozostałych wierszy macierzy na katalogach w `%TEMP%` budowanych z `tools/samples/config/`: `[Theory]` po pięciu plikach `invalid/` (kod 6, jedna linia z właściwym plikiem, ścieżką i powodem, równa jedynemu błędowi `ConfigValidation.Validate` na tych samych plikach), osobny `[Fact]` z `settings-unknown-field.json` (dowód P6), brak pliku, zły JSON, brak katalogu, poprawny katalog (kod 0, jedna linia), forma bez katalogu z seamem `Resolved` i `Invalid`, seam rzucający wyjątek przy jawnym katalogu, migawka katalogu przed i po (tylko odczyt). Sprzątanie katalogów w `finally`/`IDisposable`.
- [x] Uruchomienie testów na zalążku -- zapisać w planie nazwy czerwonych testów i ich komunikaty (kryterium 7).
- [x] `src/MediaStation.Core/Cli/CliArgs.cs`, `src/MediaStation.Core/Cli/StartDecision.cs` -- pełny parser i decyzja według Code Map.
- [x] `src/MediaStation.Core/Cli/ConfigCheck.cs`, `src/MediaStation.App/Config/CheckConfigMode.cs` -- pełna logika i format z Design Notes.
- [x] `src/MediaStation.App/CompositionRoot.cs` -- gałąź trybu i ramię decyzji według Code Map i D2.
- [x] `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs` -- nowy test kryterium 2: gałąź `--check-config` w `Start` stoi przed `InstallFileReader.Read(` zwykłego startu, przed `new JsonLinesLog(` i `SingleInstance.TryAcquire(`; jej blok nie zawiera `JsonLinesLog`, `SingleInstance`, `log.`, `AttachStopLogging`, `AttachLifecycleLogging`, `ShellWindow`, `InputHub`; kończy się `app.Shutdown(` i `return;`. Istniejące strażniki przechodzą bez osłabienia reguł (D2).
- [x] `src/MediaStation.Core/Cli/ExitCode.cs` -- komentarze według Code Map.
- [x] `docs/release.md` -- nowa sekcja `## Check the configuration of a candidate` po „Read the version of an installed app” (treść: Design Notes, D5) i krok 5: punkt P7 wskazuje tę sekcję zamiast „manual step until its ticket exists”. Inne linie bez zmian.
- [x] Build, testy i bramka z `## Verification`; zapis w planie: komenda, kod wyjścia, commit, ścieżka logu, czerwone testy.

**Acceptance Criteria:**
- Given argumenty `["--check-config", "<katalog z poprawnymi próbkami>"]`, when test przepuszcza je przez `CliArgs.Parse` i woła `CheckConfigMode` z katalogiem trybu, tak jak robi to `CompositionRoot`, then kod to 0, a wyjście to jedna linia `config ok: <pełna ścieżka katalogu>`.
- Given katalog z jednym plikiem z `invalid/`, when tryb biegnie, then kod to 6, a każda linia wyjścia odpowiada błędowi `ConfigValidation.Validate` w tej samej kolejności.
- Given `MediaStation.exe --check-config` przy chodzącej aplikacji, when proces startuje, then strażnik `CompositionRootStartupOrderTests` dowodzi, że gałąź kończy proces przed `install.json` zwykłego startu, logiem i mutexem.
- Given `docs/release.md` po zmianie, when czytamy krok 5 i nową sekcję, then są: kiedy (po `-rc.N`, przed tagiem stabilnym), jak (kopia `config\` urządzenia poza repo albo forma bez katalogu na urządzeniu, przekierowanie wyjścia, bo exe to `WinExe`), kody 0, 6 i 10 oraz zdanie, że configu urządzenia nie czyta się na maszynie deweloperskiej.
- Given zalążek z pierwszego zadania, when testy biegną, then nowe testy parsera i fixtur padają na asercji (nie na kompilacji), a po implementacji przechodzą.

## Implementation Notes

- 2026-12-05 (auto), Ticket Lead: D1, D2 i D3 z Design Notes potwierdzone bez zmian (forma bez katalogu czyta `install.json` tylko do odczytu, forma z katalogiem go nie czyta; jedno rozwiązanie katalogu danych; zły `install.json` daje istniejący kod 10).
- Maszyna etapu dev: ALDER (`B760 Pro RS/D4`, sprawdzone 2026-12-05 komendą z AGENTS.md). Baza `8517fb852d0ab31c025cd17693cc3e0767bd4a40` jest przodkiem HEAD (`git merge-base --is-ancestor`, kod 0).
- 2026-12-05 (auto), dev: ref biletu w `tickets.py` to `34` (folder `_bmad-output/backlog`); `ticket_args` = `_bmad-output/backlog 34`.
- 2026-12-05 (auto), dev: z planu usunięto dwie zabłąkane linie znacznika (`</content>`, `</invoke>`) po sekcji Verification; treść bez zmian.
- Pliki (commit: patrz `## Auto Run Result`): `src/MediaStation.Core/Cli/CliArgs.cs` (tryb `CliMode.CheckConfig`, `CheckConfigFlag`, gałąź parsera, flaga na listach trybów), `StartDecision.cs` (ramię `CheckConfig`, `TryGetCheckConfig`), `ConfigCheck.cs` (nowy, czysta funkcja Core), `ExitCode.cs` (tylko komentarze), `src/MediaStation.App/Config/CheckConfigMode.cs` (nowy, I/O), `src/MediaStation.App/CompositionRoot.cs` (gałąź trybu po `--version`, helper `ResolveDataRoot()`), testy: `CliArgsTests`, `StartDecisionTests`, `CheckConfigModeTests` (nowy), `CompositionRootStartupOrderTests`, link plików w `MediaStation.Core.Tests.csproj`; `docs/release.md` (krok 5, punkt P7, i nowa sekcja `## Check the configuration of a candidate`).
- 2026-12-05 (auto), dev: analizator `RS0030` zabrania `Path` w Core (AD-3), więc `Path.GetFullPath` jest w `CheckConfigMode` (App), a `ConfigCheck.Evaluate` dostaje pełną ścieżkę. Reszta kształtu z Design Notes bez zmian.
- 2026-12-05 (auto), dev: nazwa katalogu, której Windows nie przyjmie (np. znak NUL), daje kod 6 z trzema liniami `<plik>: nie można odczytać pliku: ...`, nie crash (`ArgumentException`/`NotSupportedException`/`PathTooLongException` w `CheckConfigMode.Check`). Dodatek ponad macierz; ma test.
- 2026-12-05 (auto), dev: dwa istniejące strażniki `CompositionRootStartupOrderTests` dostały nowe kotwice, bo odczyt `install.json` jest teraz w helperze `ResolveDataRoot()` pod `Start`: `The_data_root_is_resolved_before_the_log...` (reguły te same: odczyt → rozwiązanie → `InstallInvalid` → `DataPaths` → log → mutex; jeden `InstallFileReader.Read(`, jedno `SpecialFolder.LocalApplicationData`, jeden `new JsonLinesLog(`) i `The_version_request_is_answered_before_install_json_is_read` (kotwica `var resolution = ResolveDataRoot();`). Reguły nie osłabione, dodano sprawdzenie, że helper jest jedynym czytelnikiem.
- 2026-12-05 (auto), dev: linie wyjścia idą przez `TextWriter.WriteLine`, więc terminatorem jest `NewLine` writera (na `Console.Out` w Windows `\r\n`); D4 mówiło `\n`, test przypina terminator writera. Kodowanie to domyślne kodowanie `Console.Out`; polskie `reason` z `ConfigValidation` zależy więc od strony kodowej konsoli (`Out-String` w PowerShellu dekoduje tym samym kodowaniem).
- Parser: `--check-config --pick-keyboard` (druga flaga zaczyna się od `-`, ale nie jest flagą trybu) daje `--check-config needs a path to a config folder`, zgodnie z wierszem „zły katalog” macierzy.

### Faza czerwona (kryterium 7)

Zalążek na bazie: `CliMode.CheckConfig`, `StartDecision.CheckConfig` i `TryGetCheckConfig` (zawsze `false`), `ConfigCheck.Evaluate` i `CheckConfigMode.Run` zwracają `Ok` bez sprawdzania, parser bez gałęzi (`--check-config` = `nieznany argument`). Build zielony (`dotnet build tests/MediaStation.Core.Tests`, 0 błędów).

- Komenda: `dotnet test --filter "Category!=Desktop"` na zalążku, kod wyjścia 2, log `%TEMP%\mediastation-briefs\backlog-34-dev-test-1.log`: 6160 testów, 38 czerwonych, 6122 zielonych. Każda czerwona to asercja, nie błąd kompilacji.
- Czerwone testy (nazwa → komunikat):
  - `CliArgsTests.Check_config_without_a_folder_is_check_config_mode_with_no_directory`, `Check_config_with_a_folder_carries_the_folder` → `Assert.IsType() Failure: Value is not the exact type; Expected: Parsed, Actual: Invalid`.
  - `CliArgsTests.Check_config_with_an_empty_folder_or_a_dash_is_invalid` (3 wiersze), `Check_config_with_an_extra_argument_is_invalid`, `Check_config_followed_by_a_mode_is_a_repeated_mode` (6 wierszy), `A_mode_followed_by_check_config_is_a_repeated_mode` (5 wierszy) → `Assert.Equal() Failure: Strings differ; Expected: "tryb podano więcej niż raz" (albo inny powód); Actual: "nieznany argument: --check-config"`.
  - `StartDecisionTests.Check_config_decision_never_touches_the_instance_mutex` (2 wiersze) → `Expected: CheckConfig { Directory = ... }, Actual: Exit { Code = InvalidArguments ... }`; `Check_config_request_gives_the_folder_only_for_the_valid_shapes` → `Assert.True() Failure`.
  - `CheckConfigModeTests` (zalążek zostawia parser w `Invalid`): `A_folder_with_the_three_valid_samples_gives_exit_0_and_one_confirmation_line`, `An_invalid_sample_gives_exit_6_and_one_line_equal_to_the_one_validation_error` (po jednym wierszu na każdy z 5 plików `invalid/`), `A_field_the_candidate_does_not_know_gives_exit_6_naming_settings_json` (dowód P6), `A_missing_file_...`, `Broken_json_...`, `A_folder_that_does_not_exist_...`, `Without_a_folder_the_mode_reads_the_config_folder_of_the_resolved_data_root`, `Without_a_folder_an_invalid_install_file_gives_exit_10_...`, `With_a_folder_the_install_file_is_not_resolved`, `The_mode_changes_nothing_in_the_folder` (3 wiersze), `Every_line_is_written_with_the_line_terminator_of_the_writer` → `Assert.IsType() Failure: Expected: Parsed, Actual: Invalid` (parser zalążka).
  - `CompositionRootStartupOrderTests.The_check_config_request_is_answered_before_the_regular_start_reads_install_json_opens_the_log_or_takes_the_mutex` → `no `if (StartDecision.TryGetCheckConfig(` in Start`.
- Dwa testy dodane po fazie czerwonej (nie były w logu 1): `CheckConfigModeTests.A_folder_name_that_windows_cannot_use_gives_exit_6_and_does_not_crash`, `A_relative_folder_is_read_from_the_current_folder_and_named_with_its_full_path` (stąd 6160 → 6162).

## Plan Change Log

## Review Triage Log

### 2026-12-05 — Review pass
- verdicts: 27 findings — high 0, medium 2, low 15, false 8, maybe-false 2
- lenses: blind-hunter (15), edge-case-hunter (7), verification-gap (2), intent-alignment (3 divergence rows; the lens is descriptive)
- findings:
  - `[maybe-false]` `reject` BH1 Polish `reason` text may be garbled in redirected stdout (code page) — file and JSON path are ASCII, so the error stays locatable; the code page of a `WinExe` with redirected stdout cannot be checked here (live checks off); D4 chose the default `Console.Out`; named under `Open` in the handoff.
  - `[medium]` `patch` BH2 no process-level test of the `CompositionRoot` branch — same root cause as VG1; fixed with exact-line pins (see VG1).
  - `[false]` `reject` BH3 no-folder form may create folders — `DataPaths` only joins names (`Path.Combine`), and `CheckConfigMode` only calls `File.ReadAllText`; nothing creates a folder.
  - `[low]` `reject` BH4 relative-folder test passes when the temp folder is on another drive — everyday runs use one drive; a guard would make the test fail there instead.
  - `[low]` `reject` BH5 multi-line reason breaks "one line per error" — reasons of `ConfigValidation` are single-line; the NUL-folder test shows 3 lines; the fix adds a branch for a case nobody met.
  - `[false]` `reject` BH6 English reason in a Polish parser — the ticket (requirement 1) says "jak dla `--apply-version`", whose reason is English; the plan matrix fixes the text.
  - `[false]` `reject` BH7 a folder that starts with `-` cannot be checked — requirement 1 of the ticket demands `Invalid` for it; `.\-x` works.
  - `[low]` `reject` BH8 dead `StartDecision.CheckConfig` arm returns `InvalidArguments`, args parsed twice — the arm mirrors the `ReportVersion` arm and is unreachable; a change adds no value.
  - `[low]` `reject` BH9 broken `--check-config -x` can end with 10 when `install.json` is bad — every wrong argument list takes the regular start first (`--foo`, `--version x`, `--apply-version`); this is the existing behavior, outside the intent.
  - `[low]` `reject` BH10 startup-order tests are text-based (`"log."`, `Split`) — same style as the existing guards; failure is still a failure.
  - `[low]` `reject` BH11 only `docs/release.md` changed, no AD update — the ticket (Notes) sends AD-13 to a separate Winston task; named under `Open`.
  - `[false]` `reject` BH12 step 5 and the new section disagree on who runs the check — step 5 says the user's instance; the section says the user or the acceptance agent runs it on the device; the development PC reads no device config.
  - `[low]` `reject` BH13 exit-code table has no row for a crash — the table lists the codes of the mode; an unhandled exception is not a code of the mode.
  - `[low]` `reject` BH14 duplicate test of `settings-unknown-field.json` — the ticket asks for the explicit P6 proof beside the theory.
  - `[low]` `patch` BH15 no blank line before the `--check-config` comment in `CliArgsTests.cs` — blank line added.
  - `[low]` `patch` EC1 `catch (ArgumentException ...)` also covered `ConfigCheck.Evaluate`, so an internal fault would show as unreadable files — the `try` now covers only `GetFullPath` and the read.
  - `[maybe-false]` `reject` EC2 stdout encoding on the device — as BH1; would be low if true; what would settle it: run `--check-config` on UM760 with a Polish `reason` and read it through `Out-String`.
  - `[low]` `reject` EC3 `IOException` on a closed stdout pipe — `--version` has the same behavior; a closed pipe is the caller's choice.
  - `[low]` `reject` EC4 wrong shape takes the regular start — as BH9.
  - `[low]` `reject` EC5 line `install.json: install.json cannot be read: ...` repeats the name — the format `<file>: <reason>` is fixed by plan D3/D4 and `DataRootResolution` owns the reason text.
  - `[low]` `reject` EC6 `Dispose` catches only `IOException` — copied fixtures are not read-only; a leftover temp folder is not a test failure of the change.
  - `[false]` `reject` EC7 anchor on the call line weakens the 11.2 guard — the guard still pins read → resolve → `InstallInvalid` → `DataPaths` → log → mutex (`call` before `invalid`, `paths`, `log`, `mutex`) and now also one reader of `install.json`.
  - `[medium]` `patch` VG1 `CompositionRoot` wiring (folder, `Console.Out`, exit code) has only source-order tests; mutations such as `app.Shutdown(0)` or a dropped folder stay green — `The_check_config_request_is_answered_before_...` now pins the exact lines `var checkCode = CheckConfigMode.Run(checkFolder, ResolveDataRoot, Console.Out);`, `app.Shutdown((int)checkCode);` and the `TryGetCheckConfig` condition. A process test is outside this ticket's limits (`tools/` is not in them).
  - `[low]` `reject` VG2 no test pins parity of `LoadConfig` with `--check-config` — both call `ConfigValidation.Validate`; no concrete test named.
  - `[false]` `reject` IA1 exit code 10 beside "Ok and ConfigInvalid" in Boundaries — Ticket Lead decision D3 (2026-12-05 (auto)) confirmed it in the brief; the value already exists.
  - `[false]` `reject` IA2 requirement 2 (no `install.json`) against requirement 3 — Ticket Lead decision D1 confirmed in the brief: only the no-folder form reads it, read-only.
  - `[false]` `reject` IA3 two existing guards rewritten — anchors moved with the helper; the rules were kept and one was added (one reader).
- patches applied: 3 entries (VG1+BH2 medium, EC1 low, BH15 low). Verification after the patches: see `## Auto Run Result`.

## Design Notes

Decyzje planu (2026-12-05 (auto)):

- **D1. Forma bez katalogu czyta `install.json`; forma z katalogiem nie.** Bilet ma sprzeczność: wymaganie 2 mówi „nie czyta `install.json`”, a wymaganie 3 mówi „bez katalogu czyta `config\` zainstalowanej aplikacji (ten sam katalog co zwykły start)”. Katalog zwykłego startu zależy od `dataRoot` w `install.json` (AD-17; `install.ps1 -DataRoot` go zapisuje, a instancje testowe go używają). Bez odczytu forma bez katalogu sprawdzałaby zły katalog przy nadpisanym `dataRoot`, czyli dałaby fałszywe „0” albo fałszywe „6”, a to jest ryzyko z Notes biletu. Cel wymagania 2 (brak skutków ubocznych, działanie przy chodzącej aplikacji) zostaje: odczyt jest tylko do odczytu, bez logu i mutexu. Forma z katalogiem nie czyta `install.json` wcale.
- **D2. Jedno rozwiązanie katalogu danych.** Odczyt `install.json` + `DataRootResolution.Resolve` dla formy bez katalogu idzie przez to samo wywołanie co `Start` (np. wspólny helper `ResolveDataRoot()` w `CompositionRoot`), więc zostaje jedno `SpecialFolder.LocalApplicationData` i jedno `new JsonLinesLog(`. Gdy helper zmienia pozycje tekstu, dwa strażniki (`The_data_root_is_resolved_before_the_log...`, `The_version_request_is_answered_before_install_json_is_read`) dostają nowe kotwice, ale przypinają te same reguły: rozwiązanie → `InstallInvalid` → `DataPaths` → log → mutex w zwykłym starcie; `--version` przed jakimkolwiek odczytem `install.json`.
- **D3. Zły `install.json` w formie bez katalogu daje kod 10 (`InstallInvalid`).** To istniejąca wartość z tym samym znaczeniem (napraw `install.ps1`, nie config), więc nowa wartość `ExitCode` nie powstaje. Kod 6 zostaje tylko dla wyniku walidacji configu. Wyjście: jedna linia `install.json: <powód>`.
- **D4. Format wyjścia.** OK: jedna linia `config ok: <Path.GetFullPath(katalog)>`. Błąd: jedna linia na `ConfigError`, `{File}: {Path}: {Reason}`, a bez ścieżki `{File}: {Reason}`. Bez nagłówka i bez linii podsumowania, więc liczba linii = liczba błędów. Linie z `\n`, kodowanie domyślne `Console.Out`. Ścieżka względna katalogu jest liczona od bieżącego katalogu procesu.
- **D5. Treść sekcji `docs/release.md`.** Po angielsku, styl STE: kiedy (po tagu `-rc.N`, przed tagiem stabilnym); na urządzeniu: `& "<install root>\<version>\MediaStation.exe" --check-config | Out-String` (czyta `config\` instalacji); na innej maszynie: kopia `config\` urządzenia do katalogu poza repo i `--check-config "<katalog>"`; wynik tylko przez przekierowanie, bo exe to `WinExe`; kody: 0 = config czytelny dla kandydata, 6 = błąd (linie mówią plik, ścieżkę, powód; tag stabilny czeka, poprawka na `master`, nowe `-rc.N`), 10 = zły `install.json`, 2 = złe argumenty; tryb nie bierze mutexu, nie pisze logu i nic nie zapisuje; config urządzenia nie jest czytany na maszynie deweloperskiej.
- **D6. Logika w dwóch warstwach.** `ConfigCheck` (Core, czysta) daje kod i linie ze stanów plików; `CheckConfigMode` (App) robi tylko I/O. Testy wołają `CheckConfigMode` przez link pliku w `MediaStation.Core.Tests`, jak `SmokeMode`.

Szkic podpisów (nazwy mogą się zmienić, kształt zostaje):

```csharp
public sealed record ConfigCheckReport(ExitCode Code, IReadOnlyList<string> Lines);
public static ConfigCheckReport ConfigCheck.Evaluate(string directory, IReadOnlyDictionary<string, ConfigFileState> files);
internal static ExitCode CheckConfigMode.Run(string? directory, Func<DataRootResolution> resolveDataRoot, TextWriter output);
```

## Verification

Maszyna: ALDER (`B760 Pro RS/D4`, sprawdzone 2026-12-05 komendą z AGENTS.md). Etap dev sprawdza ją ponownie i zapisuje.

**Commands:**
- `dotnet build -c Release` -- expected: 0 błędów (na zalążku i po implementacji).
- `dotnet test --filter "Category!=Desktop"` na zalążku, raz -- expected: nowe testy parsera i fixtur czerwone na asercji, kompilacja zielona; nazwy i komunikaty w planie; pełne wyjście w `%TEMP%\mediastation-briefs\backlog-34-<etap>-test-<k>.log` według briefu etapu.
- `dotnet test --filter "Category!=Desktop"` po implementacji, raz -- expected: wszystkie testy zielone.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-34` -- expected: `GATE PASS`.

**Manual checks (if no CLI):**
- `git diff --stat 8517fb852d0ab31c025cd17693cc3e0767bd4a40` -- tylko ścieżki z Boundaries; `docs/release.md` zmienia tylko punkt P7 kroku 5 i nową sekcję; `ConfigValidation.cs`, `ConfigPreflight.cs`, `tools/samples/config/**` bez zmian.

**Live (not-applicable: live checks off):**
- Build `rc` czyta prawdziwy `config\` urządzenia (`MediaStation.exe --check-config` na UM760, kod 0) -- `not-applicable`, powód `live checks off`; robi to użytkownik albo agent odbioru przy następnym wydaniu według `docs/release.md`.
- `MediaStation.exe --check-config "<katalog>"` z prawdziwego procesu exe przy chodzącej aplikacji -- `not-applicable`, powód `live checks off`; zastępuje go strażnik `CompositionRootStartupOrderTests` i testy `CheckConfigModeTests`.

## Auto Run Result

Status: built
Etap dev, 2026-12-05, maszyna ALDER (`B760 Pro RS/D4`). Baza `8517fb852d0ab31c025cd17693cc3e0767bd4a40`; commit z tą zmianą: SHA w handoffie (plan wchodzi do tego samego commitu).
Blocking condition: brak.

**Zmiana.** Nowy tryb `MediaStation.exe --check-config [<katalog>]`: bez UI, mutexu, logu i zapisu. Czyta `apps.json`, `input.json`, `settings.json` (`ConfigFileReader`), waliduje je `ConfigValidation.Validate` bez zmian i pisze na stdout jedną linię `config ok: <pełna ścieżka>` (kod 0) albo po jednej linii na błąd `<plik>: <ścieżka JSON>: <powód>` (kod 6, `ConfigInvalid`). Bez katalogu czyta `config\` katalogu danych z `install.json` (jeden helper `ResolveDataRoot()` wspólny ze zwykłym startem; zły `install.json` = kod 10, jedna linia); z katalogiem `install.json` nie jest czytany (D1–D3 potwierdzone przez Ticket Leada). Gałąź stoi w `CompositionRoot.Start` zaraz po `--version`.

**Pliki.**
- `src/MediaStation.Core/Cli/CliArgs.cs` -- tryb `CliMode.CheckConfig`, `CheckConfigFlag`, gałąź parsera, flaga na listach trybów.
- `src/MediaStation.Core/Cli/StartDecision.cs` -- ramię `CheckConfig`, `TryGetCheckConfig`.
- `src/MediaStation.Core/Cli/ConfigCheck.cs` (nowy) -- czysta funkcja: stany plików → kod i linie.
- `src/MediaStation.Core/Cli/ExitCode.cs` -- tylko komentarze (`ConfigInvalid`, `InstallInvalid`, `<summary>`).
- `src/MediaStation.App/Config/CheckConfigMode.cs` (nowy) -- I/O trybu z seamami (katalog, rozwiązanie katalogu danych, `TextWriter`).
- `src/MediaStation.App/CompositionRoot.cs` -- gałąź trybu, ramię decyzji, helper `ResolveDataRoot()`.
- `tests/MediaStation.Core.Tests/`: `CliArgsTests.cs`, `StartDecisionTests.cs`, `CheckConfigModeTests.cs` (nowy), `CompositionRootStartupOrderTests.cs` (nowy strażnik i dwa strażniki z nowymi kotwicami), `MediaStation.Core.Tests.csproj` (linki).
- `docs/release.md` -- punkt P7 w kroku 5 i nowa sekcja `## Check the configuration of a candidate`.
- `_bmad-output/backlog/story-sprawdzenie-configu-kandydata-wydania-check-config-plan.md` -- ten plan.

**Review (thorough, jeden przebieg).** 27 wpisów: high 0, medium 2, low 15, false 8, maybe-false 2. Poprawki (patch): 3 wpisy (medium: pinezki dokładnych linii wiązania `CompositionRoot` w strażniku; low: zawężenie `try` w `CheckConfigMode.Check`; low: pusta linia w `CliArgsTests.cs`). Odroczone: 0. Odrzucone: 24, każdy z powodem w `## Review Triage Log`.

**Follow-up review recommended: false.** Poprawione: 1 wpis medium (mniej niż dwa), 0 high.

**Weryfikacja** (maszyna ALDER, commit bazowy `8517fb8…` plus zmiany z working tree; zmiany są w commicie z tym planem):
- `git merge-base --is-ancestor 8517fb852d0ab31c025cd17693cc3e0767bd4a40 HEAD` -- kod 0.
- Faza czerwona na zalążku: `dotnet test --filter "Category!=Desktop"` -- kod 2, 38 czerwonych na asercji, log `%TEMP%\mediastation-briefs\backlog-34-dev-test-1.log` (nazwy w `## Implementation Notes`).
- `dotnet build -c Release` -- kod 0, 0 błędów, log `%TEMP%\mediastation-briefs\backlog-34-dev-build-3.log` (po poprawkach z review; build 2 po implementacji: `...build-2.log`).
- `dotnet test --filter "Category!=Desktop"` po implementacji -- kod 0, 6162 zielone, 0 czerwonych, log `%TEMP%\mediastation-briefs\backlog-34-dev-test-2.log`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref backlog-34` -- `GATE PASS` (DOTNET passed=6162 failed=0 skipped=0), po implementacji (`...gate-1.log`) i po poprawkach z review (`...gate-2.log`); drugi przebieg zawiera też `dotnet test` z filtrem, więc po poprawkach test nie biegł osobno.
- `git diff --stat 8517fb8…`: tylko ścieżki z Boundaries; `ConfigValidation.cs`, `ConfigPreflight.cs`, `tools/samples/config/**` bez zmian.
- Audyt macierzy I/O: każdy wiersz ma test, który biegł i przeszedł (`CliArgsTests`, `StartDecisionTests`, `CheckConfigModeTests`, `CompositionRootStartupOrderTests`); wiersz „Bez katalogu, zły `install.json`” sprawdza kod 10 i jedną linię, a „żaden plik configu nie jest czytany” wynika ze struktury (seam nie podaje katalogu).
- Live (not-applicable: live checks off): build `rc` czyta prawdziwy `config\` urządzenia (UM760) -- `not-applicable`, powód `live checks off`; `MediaStation.exe --check-config` z prawdziwego procesu -- `not-applicable`, powód `live checks off`. Config urządzenia nie był czytany na tej maszynie.

**Ryzyka resztkowe.**
- Kodowanie stdout: polskie `reason` idzie przez domyślne kodowanie `Console.Out` `WinExe` z przekierowanym wyjściem; plik i ścieżka JSON są ASCII, ale tekst powodu może wyglądać źle w `Out-String` (BH1/EC2, maybe-false, nie sprawdzono bez uruchomienia exe). Sprawdzić przy pierwszym prawdziwym uruchomieniu na UM760.
- Wiązanie `CompositionRoot` (folder, `Console.Out`, kod wyjścia) jest chronione testami tekstu źródła, nie testem procesu; test procesu wymagałby `tools/check-release-package.ps1` (poza limitami tego biletu).
- Zły argument `--check-config` idzie zwykłym startem (czyta `install.json`, pisze wpis `start`/`invalidArguments`), jak każdy zły argument; to istniejące zachowanie.

**Open (poza limitami biletu).** AD-13 mógłby wymieniać `--check-config`: osobne zadanie Winstona. Ewentualny krok `--check-config` w `tools/check-release-package.ps1` i kod 6 wskazują na nowy bilet (placeholder `DW-NEW-backlog-34-1`, nie dopisany do `deferred-work.md`, bo to poza limitami).