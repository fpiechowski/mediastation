# Digest: analyzer B — config contracts, feature switches, packaging (commit 0775b41)

Returned 2026-12-04 by a codebase analyzer subagent (general-purpose, Sonnet). File budget 15 reached; four files read past it (listed at the end).

## Q1 – Config loading, validation, migration

**Where the files live.**
- The data root is `%LOCALAPPDATA%\MediaStation` by default (`DefaultFolderName = "MediaStation"`). An `install.json` beside the version folder can override it. `src/MediaStation.Core/Install/DataRootResolution.cs:27-28,51-66 (DataRootResolution.Resolve) @ 0775b41`
- `install.json` is the only file with a version field: `SchemaVersion = 1` (line 31), and other values are rejected (lines 79-84).
- The three config files sit in `<root>\config\`, and icons in `<root>\config\icons\`. `src/MediaStation.App/DataPaths.cs:13-16 (DataPaths.Config) @ 0775b41`
- `install.ps1` creates the `config`, `data`, `profiles` and `logs` folders. `tools/install.ps1:124 @ 0775b41`

**Load path (load-bearing).**
- `CompositionRoot.LoadConfig` calls `ConfigFileReader.ReadAll(ConfigDir, ConfigPreflight.RequiredFiles)`, then `ConfigValidation.Validate(files)`. `src/MediaStation.App/CompositionRoot.cs:187-188 (LoadConfig) @ 0775b41`
- Every error is logged as `configError` with file, path and reason. `CompositionRoot.cs:189-196 @ 0775b41`
- The reader returns Present, Missing or Unreadable states. `src/MediaStation.App/Config/ConfigFileReader.cs:22-32 (ConfigFileReader.Read) @ 0775b41`
- Required files: `apps.json`, `input.json`, `settings.json`. `src/MediaStation.Core/Config/ConfigPreflight.cs:50-55 (ConfigPreflight.RequiredFiles) @ 0775b41`

**Validation steps, per file.** `src/MediaStation.Core/Config/ConfigValidation.cs:85-129 (ConfigValidation.Load) @ 0775b41`
1. Preflight rejects a missing file, an unreadable file, and invalid JSON. `ConfigPreflight.cs:77-101 (CheckFile, CheckJson) @ 0775b41`
2. Strict deserialization reports the first structural error only. `ConfigValidation.cs:105-118 @ 0775b41`
3. Semantic rules run and collect all errors. `ConfigValidation.cs:126-128 @ 0775b41`; settings rules `ConfigValidation.cs:583-638 (CheckSettings) @ 0775b41` (positive numbers, timeouts ≤ 600 s, ranges, `cdpConnectTimeout < startingTimeout`, `moonlightExe` fully qualified, `update.repo` as `owner/name`).

**Schemas.**
- No hand-written JSON Schema files. The C# records (`AppsConfig`, `InputConfig`, `Settings`) are the schema. `ContractJson.ExportSchemas` exports them (`apps-config.schema.json` …) with `additionalProperties=false`. `src/MediaStation.Core/Contracts/ContractJson.cs:118-130,176 @ 0775b41`
- Export goes to `web/contracts/schema`, git-ignored. `tests/MediaStation.Core.Tests/SchemaExportTests.cs:6-15 @ 0775b41`; `.gitignore:5-6 @ 0775b41`
- The runtime does not read the schema files; it reads the records through `ConfigJson.Options`. `ContractJson.cs:129 @ 0775b41`

**Unknown, missing, newer.**
- **Unknown field (load-bearing).** `UnmappedMemberHandling = Disallow` and `AllowDuplicateProperties = false` turn an unknown field or duplicate key into an error ("nieznane pole 'x'", "zduplikowany klucz"). `ConfigValidation.cs:684-698 (ConfigJson.CreateOptions), 150-158 (StructureError) @ 0775b41`
- **Missing field.** `Settings` has a default for every field, so `{}` is valid. `src/MediaStation.Core/Config/Settings.cs:3-41 @ 0775b41`. `InputConfig.Gamepad` and `Timing` default when absent; explicit `null` disables a gamepad button. `src/MediaStation.Core/Config/InputConfig.cs:12-16,32-34 @ 0775b41`. Constructor parameters without defaults are required (`AppsConfig.Apps`, `InputConfig.Devices`, `GamepadHome`): "brak wymaganego pola". `ContractJson.cs:34 (RespectRequiredConstructorParameters)`; `ConfigValidation.cs:166-172 @ 0775b41`
- **Newer version.** `settings.json`, `apps.json`, `input.json` have no schema or version field. No config migration. A `schemaVersion` key would be an unknown field and rejected (consequence of Disallow).
- **Failure outcome.** A config error: `LoadedConfig` null, Orchestrator does not start, shell receives the errors, process stays alive. `CompositionRoot.cs:335-339 @ 0775b41`. CLI/smoke exit `ConfigInvalid = 6`. `src/MediaStation.Core/Cli/StartDecision.cs:147`; `src/MediaStation.Core/Cli/ExitCode.cs:35 @ 0775b41`. The supervisor records a version that blocks on config as rejected. `src/MediaStation.Core/Supervise/SupervisorRun.cs:309 @ 0775b41`
- The app writes `input.json` only from `--calibrate-input --pick-keyboard`. `src/MediaStation.Core/Input/KeyboardButtonMapping.cs:37,50`; `src/MediaStation.App/Calibration/InputConfigFile.cs:38 @ 0775b41`

## Q2 – Feature switches

No general feature-flag mechanism. No `enabled`/`features` field in `Settings`, `AppsConfig`, `InputConfig`. No `import.meta.env`, Vite `define` or `__X__` flag in `web/`. No `Directory.Build.props` found.

| Switch | Defined | Read by | Default |
|---|---|---|---|
| `SHELL_DEV_SERVER` compile constant (load-bearing) | `src/MediaStation.App/MediaStation.App.csproj:72-73` (true when `Configuration == Debug`) | `Shell/ShellOrigin.cs:16-31` (`IsDevServer`); `Shell/ShellWindow.xaml.cs:55` (`#if !SHELL_DEV_SERVER`) | Debug on, Release off |
| `SkipWebBuild` MSBuild property | `MediaStation.App.csproj:83,87` | skips `BuildWeb` target | unset |
| `MEDIASTATION_DEBUG_CRASH` env | `Core/Diagnostics/DebugCrash.cs:32` | `CompositionRoot.cs:175` | off |
| `MEDIASTATION_DEBUG_HANG_UI` env | `Core/Diagnostics/DebugHangUi.cs:14` | `CompositionRoot.cs:168` | off |
| `MS_INPUT_TRACE=1` env | `Platform/Input/TracingInputTarget.cs:11` | `CompositionRoot.cs:250,613` | off |
| `MEDIASTATION_UPDATE_API` env | `Core/Update/UpdateEndpoint.cs:16` | `CompositionRoot.cs:385` | not read by analyzer |
| `MEDIASTATION_SUPERVISOR_PID` env | `Core/Supervise/SupervisedChild.cs:12` | `CompositionRoot.cs:323,326` | unset |
| `settings.json` `update.channel` (`release`/`prerelease`) | `Core/Config/Settings.cs:49-58` | the Updater | `release` |
| CLI mode switches | `Core/Cli/CliArgs.cs:90-103` (`--smoke`, `--calibrate-input`, `--pick-keyboard`, `--supervise`, `--version`, `--rollback-to`, `--apply-version`) | `StartDecision` | normal run |

Paths under `src/MediaStation.App/` or `src/MediaStation.Core/` @ 0775b41. The `SHELL_DEV_SERVER` build also disables the Updater. `ShellOrigin.cs:15 @ 0775b41`

## Q3 – Packaging: one version of each part per release

- Two projects in `src/`: `MediaStation.App` (WPF WinExe, `net10.0-windows`, references Core) and `MediaStation.Core`. `MediaStation.App.csproj:4-5,32 @ 0775b41`
- **Web build is an MSBuild target (load-bearing).** `BuildWeb` runs `BeforeBuild` of the App unless design-time or `SkipWebBuild=true`. `MediaStation.App.csproj:87-117 @ 0775b41`: builds `MediaStation.Core.Tests`; runs `dotnet test --filter Category=SchemaExport` (schemas to `web/contracts/schema`); `npm ci` if needed, `npm run contracts:generate` (`web/scripts/contracts.mjs:14-19,32-47`); Debug: `npm run typecheck`, else `npm run build:shell` and copy `web/shell/dist` to `<exe>/shell`; always `npm run build:page`, copy `runtime.js` to `<exe>/page/runtime.js`.
- Driver manifests `web/page/drivers/**/manifest.json` copied to `<exe>/page/drivers/`. `MediaStation.App.csproj:84 @ 0775b41`
- **Version of the whole.** `tools/package.ps1 -Version X` runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=X -p:IncludeSourceRevisionInInformationalVersion=false`, checks `MediaStation.exe` ProductVersion X and `page\runtime.js`, zips with `.sha256`. `tools/package.ps1:63-68 @ 0775b41`
- **Release workflow.** A `v<semver>` tag is the only version source; workflow runs `tools/run-gates.ps1 -Ref release`, `package.ps1`, `check-release-package.ps1`, `gh release create`. `.github/workflows/release.yml:25-35,51-79 @ 0775b41`
- `web/package.json:4` `"version": "0.0.0"`, not tied to the release; one package holds one web build.
- **Run-time compatibility checks.** Shell-host envelope `Envelope.Version = 1`; C# rejects another `v`. `src/MediaStation.Core/Contracts/Envelope.cs:12`; `ContractJson.cs:87-89 @ 0775b41`. Page envelope checks `v !== ENVELOPE_VERSION`. `web/page/runtime/envelope.ts:54 @ 0775b41`. Drivers report `driverVersion` matching `DriverManifest.DriverVersion`. `src/MediaStation.Core/Config/DriverManifest.cs:18,109 @ 0775b41`

## Not found

Searched `src`, `web/page`, `web/shell/src`, `web/scripts` @ 0775b41: `migrat|schemaVersion|configVersion|upgrade` (outside `install.json`) — no config migration or version; `feature ?flag|enabled|experimental` over Config and `ShellSnapshot` — no feature flags; `import.meta.env|define:|__[A-Z_]+__` — no web build flags (`web/shell/vite.config.ts` has only dev-server config).

Read past the cap: `DataRootResolution.cs` 25-67, `web/shell/vite.config.ts`, `ShellOrigin.cs` 10-32, `CompositionRoot.cs` two ranges. Not opened: `UpdateEndpoint.cs`, `Updater.cs`, `ci.yml`, `run-gates.ps1`, `docs/release.md`, `CheckApps`/`CheckInput` rules (`ConfigValidation.cs:251-582`).
