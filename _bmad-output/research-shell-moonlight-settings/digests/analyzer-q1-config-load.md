# Digest: config load, validation and error reaction at `6437203c`

## Short answer

- The app reads `apps.json`, `input.json` and `settings.json` once per process start, in `LoadConfig`. No code reads them again for a reload, and no watcher is on the config folder.
- App does the file I/O and Core validates pure text states. Each file goes through preflight (missing, unreadable, JSON syntax), then strict deserialization, then semantic rules.
- Every error becomes a `ConfigError(File, Path, Reason)` with a Polish reason. Each one is logged as `configError`.
- In the main mode a config error does not end the process. The shell window opens and shows the config error screen, and the Orchestrator and all code after it in `StartRun` (the input hub included) do not start.
- In `--calibrate-input` and `--smoke` the process ends with exit code 6. `--check-config` prints the errors on stdout and exits with 6.
- The validation takes text, not files. One production call site already validates text made in memory.

## Call stack at start (main mode)

- `src/MediaStation.App/CompositionRoot.cs:81-99 (CompositionRoot.Start) @ 6437203c`: `--version` and `--check-config` end before the data root, log and mutex.
- `src/MediaStation.App/CompositionRoot.cs:104-111 (CompositionRoot.Start) @ 6437203c`: resolves the data root from `install.json`. An invalid one ends the process with `ExitCode.InstallInvalid` before any log entry.
- `src/MediaStation.App/CompositionRoot.cs:179 (CompositionRoot.Start) @ 6437203c`: calls `StartRun`.
  - `src/MediaStation.App/CompositionRoot.cs:329 (CompositionRoot.StartRun) @ 6437203c`: `LoadConfig(log, checkIcons: true)`.
    - **[load-bearing]** `src/MediaStation.App/CompositionRoot.cs:201-234 (CompositionRoot.LoadConfig) @ 6437203c`: reads the three files, validates, logs each error as `configError` with `file`, `path`, `reason`, and sets `CompositionRoot.Config`.
      - `src/MediaStation.App/Config/ConfigFileReader.cs:11-32 (ConfigFileReader.ReadAll, ConfigFileReader.Read) @ 6437203c`: `File.ReadAllText` per file; an I/O exception becomes a state.
      - `src/MediaStation.Core/Config/ConfigPreflight.cs:31-41 (ConfigFileState.FromReadError) @ 6437203c`: file or folder not found gives `Missing`; `IOException`, `UnauthorizedAccessException` and `SecurityException` give `Unreadable`; any other exception goes on.
      - **[load-bearing]** `src/MediaStation.Core/Config/ConfigValidation.cs:57-70 (ConfigValidation.Validate) @ 6437203c`: one `Load` per file, in the order apps, input, settings. `Config` is non-null only when the error list is empty.
    - `src/MediaStation.App/CompositionRoot.cs:215-230 (CompositionRoot.LoadConfig) @ 6437203c`: a missing icon file is a warning `appIconMissing`, not an error.
  - `src/MediaStation.App/CompositionRoot.cs:332 (CompositionRoot.StartRun) @ 6437203c`: builds the bootstrap snapshot, `rev: 0`.
    - **[load-bearing]** `src/MediaStation.Core/Config/ShellSnapshotFactory.cs:12-27 (ShellSnapshotFactory.FromConfig) @ 6437203c`: with errors the screen is `ShellScreen.ConfigError`, the snapshot carries the whole error list and the app list is empty.
  - `src/MediaStation.App/CompositionRoot.cs:339-348 (CompositionRoot.StartRun) @ 6437203c`: creates `ReadinessSignal`, `ShellBridge` and `ShellWindow`, then `window.Show()`. This runs before the config result is checked.
  - **[load-bearing]** `src/MediaStation.App/CompositionRoot.cs:351-355 (CompositionRoot.StartRun) @ 6437203c`: `if (result.Config is not { } config) return;`. The comment says the Orchestrator does not start, the shell gets `ConfigError` and the process lives.

## Validation pipeline for one file

**[load-bearing]** `src/MediaStation.Core/Config/ConfigValidation.cs:85-129 (ConfigValidation.Load) @ 6437203c`:

1. A file name with no key in the dictionary counts as `Missing` (line 92).
2. Preflight runs. An error stops this file (lines 93-97).
3. `JsonSerializer.Deserialize<T>(text, ConfigJson.Options)` runs. A `JsonException` or `NotSupportedException` gives one structure error and stops this file (lines 104-118).
4. A `null` root gives `"oczekiwano obiektu, a nie null"` at path `$` (lines 120-124).
5. The semantic rules of the file run and add all their errors (lines 126-128).

Facts about the pipeline:

- Each file is independent. An error in one file does not stop the other two (`src/MediaStation.Core/Config/ConfigValidation.cs:61-64 (ConfigValidation.Validate) @ 6437203c`).
- A file gives at most one structure error, because the deserializer stops at the first. Semantic rules give all errors (`src/MediaStation.Core/Config/ConfigValidation.cs:33-37 (ConfigValidation) @ 6437203c`, class comment).
- The text is parsed two times: `JsonDocument.Parse` in preflight, then `Deserialize`.
- **[load-bearing]** `src/MediaStation.Core/Config/ConfigValidation.cs:684-698 (ConfigJson.CreateOptions) @ 6437203c`: the options copy `ContractJson.ReadOptions` and add `UnmappedMemberHandling = Disallow`, `AllowDuplicateProperties = false`, `AllowOutOfOrderMetadataProperties = true`.
- The structure reason comes from regex matches on the English exception message of System.Text.Json (`src/MediaStation.Core/Config/ConfigValidation.cs:133-143 (ConfigValidation) @ 6437203c`).

## Reaction per case

| Case | Error record | Citation |
|---|---|---|
| Missing file | `(file, null, "brak pliku")` | `src/MediaStation.Core/Config/ConfigPreflight.cs:79 (ConfigPreflight.CheckFile) @ 6437203c` |
| Unreadable file | `(file, null, "nie można odczytać pliku[: <detail>]")` | `src/MediaStation.Core/Config/ConfigPreflight.cs:80-83 (ConfigPreflight.CheckFile) @ 6437203c` |
| Malformed JSON | `(file, <path>, "nieczytelny JSON (linia N, znak M)")`; path from `ex.Path` or `JsonErrorPath.Locate` | **[load-bearing]** `src/MediaStation.Core/Config/ConfigPreflight.cs:88-102 (ConfigPreflight.CheckJson) @ 6437203c` |
| Unknown field | `(file, <path>, "nieznane pole „<name>”")` | **[load-bearing]** `src/MediaStation.Core/Config/ConfigValidation.cs:145-155 (ConfigValidation.StructureError) @ 6437203c` |
| Out-of-range value | one error per broken rule, for example `"port <n> poza zakresem 9220–9239"` | `src/MediaStation.Core/Config/ConfigValidation.cs:291-295 (ConfigValidation.CheckApps) @ 6437203c` |

The other structure reasons are in "Checks that reject or throw" below.

## What the user sees and what the process does

### Main mode

- The page shows an empty screen until the first snapshot (`web/shell/src/App.tsx:38-41 (App) @ 6437203c`).
- For `screen === 'configError'` it renders `ConfigErrorScreen` with `snapshot.configErrors` (`web/shell/src/App.tsx:46-47 (App) @ 6437203c`).
- **[load-bearing]** `web/shell/src/ConfigErrorScreen.tsx:6-30 (ConfigErrorScreen) @ 6437203c`: 
  - Heading: `Coś nie gra w konfiguracji`.
  - Hint: `Popraw pliki w %LOCALAPPDATA%\MediaStation\config i uruchom MediaStation ponownie.` This is fixed text. The app reads from the config folder of the resolved data root (`src/MediaStation.App/CompositionRoot.cs:64 (CompositionRoot.ConfigDir) @ 6437203c`).
  - One list row per error: file, path when not null, reason.
  - The component comment says the screen has no focus and no actions.
- The screen shows the first 5 errors, then `…i jeszcze K błędów` (`web/shell/src/configErrors.ts:5-29 (MAX_VISIBLE_ERRORS, visibleErrors, hiddenLabel) @ 6437203c`). The log has all of them.
- The process stays alive with the shell window. `CompositionRoot.Config` stays `null` (`src/MediaStation.App/CompositionRoot.cs:73-76 (CompositionRoot.Config) @ 6437203c`).
- Not created, because they are after the `return` in `StartRun`: managed windows, the keyboard window, the updater setup, `OrchestratorLoop` (lines 357-409), `loop.Start()` (line 557) and the main `InputHub` (line 631).
- The bootstrap snapshot is the only snapshot. The bridge sends it when the page says `ready` and logs `shellReady` and `snapshotPublished` (`src/MediaStation.App/Shell/ShellBridge.cs:148-160 (ShellBridge.OnWebMessage) @ 6437203c`). The comment at `src/MediaStation.App/CompositionRoot.cs:331 (CompositionRoot.StartRun) @ 6437203c` says the bootstrap snapshot is not logged. `ShellOutbox` was not read.

### Under the supervisor

- **[load-bearing]** `src/MediaStation.App/Shell/ShellBridge.cs:201-215 (ShellBridge.LogSnapshotPublished) @ 6437203c`: the first snapshot with config errors that reaches a ready page calls `_onConfigBlocked` once. The home-screen callback needs zero config errors, so the child never reports readiness.
- `src/MediaStation.App/Supervise/ReadinessSignal.cs:48-74 (ReadinessSignal.SignalConfigBlocked, ReadinessSignal.SetOnce) @ 6437203c`: sets the named event of the supervisor once and logs `configBlockedSignaled`. A child with no supervisor pid does nothing.
- **[load-bearing]** `src/MediaStation.Core/Supervise/SupervisorRun.cs:380-459 (SupervisorRun.WaitForChildAsync) @ 6437203c`: the supervisor waits on the config-blocked event only when `run.Policy.IsActive` (line 390). If that event comes first, the child has not exited and readiness is not set, it logs `superviseChildConfigBlocked` and kills the child (lines 416-449).
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:304-315 (SupervisorRun.RunAsync) @ 6437203c`: on probation the rejection reason is `configErrors` when the event was set or the exit code is 6. `OnFailedStart` then decides about a rollback.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:186-197 (SupervisorRun) @ 6437203c`: the class comment says probation is a supervisor started with `--rollback-to`, and the third start in a row without readiness sends the task back to the previous version.
- With no active probation the supervisor does not wait on the config-blocked event. What `ReadinessDeadline()` returns then is in `RollbackPolicy.cs`, which was not read.
- `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:27-28 (SupervisorBackoff.ShouldRestart) @ 6437203c`: exit code 6 is an intended end, so the supervisor does not restart the child. The main mode itself never exits with 6: the search for `ConfigInvalid` in `src` found it only in the calibration, smoke and check-config paths and the supervisor.
- `docs/release.md:145-148 (Release day) @ 6437203c`: states that an unknown field stops the Orchestrator and the supervisor records the version as rejected.

### Other modes

- `--calibrate-input`: `LoadConfig`, then exit code `ConfigInvalid` with no window (`src/MediaStation.App/CompositionRoot.cs:249-254 (CompositionRoot.StartCalibration) @ 6437203c`; `src/MediaStation.Core/Cli/StartDecision.cs:174-179 (StartDecision.CalibrationExit) @ 6437203c`).
- `--smoke`: the report is `configInvalid` with exit code 6 (`src/MediaStation.App/Smoke/SmokeMode.cs:50-52 (SmokeMode.ReportAsync) @ 6437203c`; `src/MediaStation.Core/Smoke/SmokeFlow.cs:281 (SmokeFlow.ConfigInvalid) @ 6437203c`).
- `--check-config [<folder>]`:
  - It reads the folder, or the config folder of the data root when no folder is given (`src/MediaStation.App/Config/CheckConfigMode.cs:21-71 (CheckConfigMode.Run, CheckConfigMode.Check) @ 6437203c`).
  - It calls the same `Validate` and writes one stdout line per error, `<file>: <path>: <reason>` or `<file>: <reason>`, with exit code 6. With no error it writes `config ok: <folder>` with exit code 0 (`src/MediaStation.Core/Cli/ConfigCheck.cs:22-42 (ConfigCheck.Evaluate) @ 6437203c`).
  - It writes no log entry, takes no mutex and opens no window (`docs/release.md:280-284 (Check the configuration of a candidate) @ 6437203c`).
  - An invalid `install.json` gives one line and `InstallInvalid` (`src/MediaStation.Core/Cli/ConfigCheck.cs:48-53 (ConfigCheck.InstallInvalid) @ 6437203c`).
- `--supervise`: reads no config file (`src/MediaStation.App/CompositionRoot.cs:148-154 (CompositionRoot.Start) @ 6437203c`).
- Exit code 6 is `ConfigInvalid` (`src/MediaStation.Core/Cli/ExitCode.cs:31-36 (ExitCode.ConfigInvalid) @ 6437203c`).

## When the files are read

- **[load-bearing]** `LoadConfig` has three call sites, one per start mode: `src/MediaStation.App/CompositionRoot.cs:249 (CompositionRoot.StartCalibration) @ 6437203c`, `src/MediaStation.App/CompositionRoot.cs:320 (CompositionRoot.StartSmoke) @ 6437203c`, `src/MediaStation.App/CompositionRoot.cs:329 (CompositionRoot.StartRun) @ 6437203c`. Each runs once per process.
- `--check-config` reads them once, in its own process (`src/MediaStation.App/Config/CheckConfigMode.cs:58 (CheckConfigMode.Check) @ 6437203c`).
- Later touches of the config folder, none of which is a reload:
  - `--calibrate-input --pick-keyboard` reads `input.json` again at the end and replaces it (`src/MediaStation.Core/Input/KeyboardPick.cs:46 (KeyboardPick.Finish) @ 6437203c`; `src/MediaStation.App/Calibration/InputConfigFile.cs:24-34 (InputConfigFile.ReadText, InputConfigFile.ReplaceText) @ 6437203c`).
  - The supervisor reads write and creation times of the files in the config folder, not their text. It does this when the rejected list has a `configErrors` entry (`src/MediaStation.Core/Supervise/SupervisorRun.cs:729-750 (SupervisorRun.ClearRejected) @ 6437203c`; `src/MediaStation.App/Supervise/VersionFolderStore.cs:146-168 (ConfigFolderStamp.LatestWrite) @ 6437203c`).
  - Icon files are checked for existence once, in `LoadConfig` of the main mode (line 218).
- A fix of a config file takes effect only at the next process start. The hint text on the error screen says the same.

## Can the validation run on text that did not come from a file

Yes.

- `ConfigValidation.Validate` is public and takes `IReadOnlyDictionary<string, ConfigFileState>`. `ConfigFileState.Present(string Text)` holds plain text (`src/MediaStation.Core/Config/ConfigPreflight.cs:20 (ConfigFileState.Present) @ 6437203c`). Core does no I/O (`src/MediaStation.Core/Config/ConfigPreflight.cs:13 (ConfigFileState) @ 6437203c`, comment).
- **[load-bearing]** `src/MediaStation.Core/Input/KeyboardButtonMapping.cs:105-113 (KeyboardButtonMapping.ApplyCore) @ 6437203c`: production code serializes a changed `JsonNode` to text in memory and validates that text before any write. It passes a dictionary with only `input.json` and keeps only the errors of that file.
- There is no public entry for one file. `Load<T>` is private (`ConfigValidation.cs:85`) and `ConfigPreflight.CheckFile` is internal (`ConfigPreflight.cs:77`). `Validate` with one key reports the other two files as `brak pliku`, so the caller must filter.
- `ConfigPreflight.Check` is public and does preflight only (`src/MediaStation.Core/Config/ConfigPreflight.cs:61-74 (ConfigPreflight.Check) @ 6437203c`). The search found no non-test caller.
- `ConfigJson.Options` is public (`src/MediaStation.Core/Config/ConfigValidation.cs:686 (ConfigJson.Options) @ 6437203c`).
- Tests pass text directly: a count search for `ConfigFileState.Present(` gives 18 hits in `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` and 10 in `ConfigPreflightTests.cs`. These files were not read.

## Checks that reject or throw

### Read and preflight

- `ConfigFileReader.Read` catches only exceptions that `FromReadError` maps. Others go up; `LoadConfig` has no catch (`src/MediaStation.App/Config/ConfigFileReader.cs:28 (ConfigFileReader.Read) @ 6437203c`).
- `CheckConfigMode.Check` catches `ArgumentException`, `NotSupportedException` and `PathTooLongException` for a bad folder name and marks all three files unreadable (`src/MediaStation.App/Config/CheckConfigMode.cs:60-68 (CheckConfigMode.Check) @ 6437203c`).
- `Validate` throws on a `null` dictionary (`ConfigValidation.cs:59`).

### Structure (`src/MediaStation.Core/Config/ConfigValidation.cs:145-201 (ConfigValidation.StructureError, ConfigValidation.NotSupportedError) @ 6437203c`)

- Unknown field: `nieznane pole „x”`.
- Duplicate key: `zduplikowany klucz „x”`.
- Missing required field: `brak wymaganego pola „x”` or `brak wymaganych pól …`.
- Unknown `type`: `nieznany typ „x” (dozwolone: …)`.
- Missing `type`: `brak pola „type” (dozwolone: …)`.
- `null` not allowed: `pole nie może być null`.
- Message matches "could not be converted to": `zła wartość albo typ`.
- Any other message: `niezgodne ze schematem`.

### `apps.json` (`src/MediaStation.Core/Config/ConfigValidation.cs:233-384 (ConfigValidation.CheckTitleAndIcon, ConfigValidation.CheckApps, ConfigValidation.CheckBack) @ 6437203c`)

- `null` entry; empty `title`; empty `icon`; `icon` with `..`, a path separator or a forbidden character.
- `id` not kebab-case; duplicate `id`.
- web: `service` not kebab-case; `cdpPort` outside 9220–9239 (`CdpPortMin`, `CdpPortMax`, lines 40-41); duplicate `cdpPort`.
- moonlight: `host` without `app` or the reverse; empty `host` or `app`; a second entry in app mode.
- native: empty `exe`; `args` null; a `null` element in `args`.
- `back`: null; not `home` or `key:<name>`; unknown key name.

### `input.json` (`src/MediaStation.Core/Config/ConfigValidation.cs:386-576 (ConfigValidation.CheckInput, ConfigValidation.CheckHid, ConfigValidation.CheckGamepad) @ 6437203c`)

- `null` device; empty or duplicate signature; `*` signature with a source other than `keyboard`; `*` inside a signature.
- `keys`: key not `0xNN`; code outside 0x01–0xFE; duplicate code; the same code with another kind in another device.
- `hid`: section on a device that is not `remote`; key format; page not 0x000C; usage 0, 0x0223 or 0x0224; value not `keyboard`; duplicate key; second key for the same Action.
- `gamepad` null; a `gamepadHome` button with its own mapping.
- `gamepadHome`: duplicate button; fewer than 2 different buttons.
- `timing`: each of the three values must be above 0; `repeatDelayMs` and `repeatDelayMs + repeatIntervalMs` must be below `InputPolicy.MaxRepeatHoldMs` (`src/MediaStation.Core/Config/ConfigValidation.cs:640-668 (ConfigValidation.CheckPositive, ConfigValidation.CheckRepeatFitsHold) @ 6437203c`).

### `settings.json` (`src/MediaStation.Core/Config/ConfigValidation.cs:578-638 (ConfigValidation.CheckSettings) @ 6437203c`)

- Above 0: `ratingPendingDays`, `startingTimeout`, `stoppingTimeout`, `cdpConnectTimeout`, `cdpReconnectTimeout`, `windowResultTimeout`.
- At most 600 (`MaxTimeoutSeconds`, line 48): `startingTimeout`, `stoppingTimeout`, `cdpReconnectTimeout`, `windowResultTimeout`.
- `foregroundSettleMs` and `pauseConfirmMs`: 100–2000.
- `cdpConnectTimeout` must be below `startingTimeout`.
- `moonlightExe`, when given: not empty and a full path.
- `update.repo`: must match `owner/name`.

## Looked for and not found (all at `6437203c`)

- **A reload or a watcher on the config folder.** `git grep -n -E "ConfigFileReader\.|ConfigValidation\.Validate|ConfigPreflight\.Check\(|LoadConfig\(|FileSystemWatcher" 6437203c -- src tools web`: `FileSystemWatcher` is only in `src/MediaStation.App/Supervise/ApplyVersionRequestWatcher.cs:27,58` (staging folder) and `src/MediaStation.Core/BannedSymbols.txt:13`.
- **Code that runs `--check-config` by itself (updater, installer, a tools script).** `git grep -n -E "check-config|CheckConfig\b" 6437203c` with the excluded paths left out: only the CLI parsing, `CompositionRoot` and `docs/release.md`. The `Write-CheckConfig` hits in `tools/` are another function, which writes config files for checks.
- **An installer step that writes the three config files.** `git grep -n -i "config" 6437203c -- tools/install.ps1` and `git grep -n -E "\.json|Copy-Item" 6437203c -- tools/install.ps1`: only the folder creation at `tools/install.ps1:124` and `install.json`.
- **A checked-in JSON schema file for the config files.** `git ls-tree -r --name-only 6437203c -- src web tools docs tests` filtered on `schema`: only `tests/MediaStation.Core.Tests/SchemaExportTests.cs` and `tools/coverage-map.schema.md`.
- **Config validation in the web shell.** Not searched beyond the three shell files; they only render the error list.

## File budget

The cap of 15 files is reached. Files read:

1. `src/MediaStation.Core/Config/ConfigPreflight.cs`
2. `src/MediaStation.Core/Config/ConfigValidation.cs`
3. `src/MediaStation.App/CompositionRoot.cs` (lines 1-420)
4. `src/MediaStation.App/Config/ConfigFileReader.cs`
5. `src/MediaStation.App/Config/CheckConfigMode.cs`
6. `src/MediaStation.Core/Cli/ConfigCheck.cs`
7. `src/MediaStation.Core/Input/KeyboardButtonMapping.cs`
8. `src/MediaStation.Core/Config/ShellSnapshotFactory.cs`
9. `src/MediaStation.App/Supervise/ReadinessSignal.cs`
10. `src/MediaStation.App/Shell/ShellBridge.cs` (lines 20-235)
11. `src/MediaStation.Core/Supervise/SupervisorRun.cs` (lines 150-345 and 370-480)
12. `web/shell/src/App.tsx`
13. `web/shell/src/ConfigErrorScreen.tsx`
14. `web/shell/src/configErrors.ts`
15. `docs/release.md` (lines 140-150 and 274-300)

Lines from these files come from `git grep` hits with context only, not from a full read: `ExitCode.cs`, `StartDecision.cs`, `SupervisorBackoff.cs`, `SmokeMode.cs`, `SmokeFlow.cs`, `KeyboardPick.cs`, `InputConfigFile.cs`, `VersionFolderStore.cs`, `SupervisorRun.cs:729-750`, `tools/install.ps1`.

Left unread:

- `ShellWindow.cs` and `ShellOutbox`: how the page loads and what `MarkReady` returns.
- `RollbackPolicy.cs` and `RejectedVersions.cs`: the third-failure rule, `ReadinessDeadline` and `ClearOnReady`.
- `InstallFileReader.cs`: the checks on `install.json`.
- `ContractJson.cs`, `Settings.cs`, `AppsConfig.cs`, `InputConfig.cs`: the base read options, and which fields are required or have defaults.
- `DriverManifest.cs`: a separate manifest check that names `apps.json`.
- `tools/samples/config/`: sample and invalid config files, seen by name only.
