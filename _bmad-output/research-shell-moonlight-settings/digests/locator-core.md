# Locator digest: src/MediaStation.Core, tests/MediaStation.Core.Tests @ 6437203c

**Digest, commit `6437203c`.** I searched only `src/MediaStation.Core` and `tests/MediaStation.Core.Tests`. Where behaviour lives in App, tools, web or workflows, I cite the tests in the area that show or pin it. I did not open those implementation files.

## 1. (how) Config loading, validation, errors

**Loading**
- `src/MediaStation.Core/Config/ConfigPreflight.cs:50-55` (ConfigPreflight) @ 6437203c: three required files, `apps.json`, `input.json`, `settings.json`.
- `tests/MediaStation.Core.Tests/MediaStation.Core.Tests.csproj:31` (ItemGroup) @ 6437203c: the file reader is `src/MediaStation.App/Config/ConfigFileReader.cs`. Core does no I/O.
- `src/MediaStation.Core/Config/ConfigPreflight.cs:31` (FromReadError) @ 6437203c: file or folder not found gives Missing. I/O or access errors give Unreadable.

**Validation**
- `src/MediaStation.Core/Config/ConfigValidation.cs:57,85` (Validate, Load) @ 6437203c: each file goes through preflight, strict deserialization, then semantic rules.
  - A structural error stops that file at the first one. Semantic errors are all collected.
  - Order is apps, input, settings. `Config` is non-null only with zero errors.

**Reactions** (reasons are in Polish)
- Missing: `brak pliku`, no path. Unreadable: `nie można odczytać pliku: …`. `src/MediaStation.Core/Config/ConfigPreflight.cs:77` (CheckFile) @ 6437203c
- Malformed JSON: `nieczytelny JSON (linia N, znak M)` plus a JSON path. `src/MediaStation.Core/Config/ConfigPreflight.cs:88` (CheckJson) @ 6437203c
- Unknown field (field names are case-sensitive) or duplicate key: `nieznane pole „x”`, `zduplikowany klucz`.
  - `src/MediaStation.Core/Config/ConfigValidation.cs:145` (StructureError) @ 6437203c
  - `src/MediaStation.Core/Config/ConfigValidation.cs:692-694` (ConfigJson.CreateOptions) @ 6437203c
- Wrong type, null, or missing required field: a Polish reason from the same StructureError.
- Out of range: a Polish message with the limit. `src/MediaStation.Core/Config/ConfigValidation.cs:251,386,583` (CheckApps, CheckInput, CheckSettings) @ 6437203c
- A missing icon file is not an error; the tile gets a null icon. `src/MediaStation.Core/Config/ConfigValidation.cs:19-27` (LoadedConfig) @ 6437203c

**What the user sees and what the process does**
- Normal run: the snapshot has screen `configError`, the list of file, path and reason, and no apps. `src/MediaStation.Core/Config/ShellSnapshotFactory.cs:12-26` (FromConfig) @ 6437203c. The page rendering is in `web/shell`, outside my area. Exit codes apply only to modes without an error screen (`src/MediaStation.Core/Cli/ExitCode.cs:36`, ConfigInvalid = 6).
- Supervised version on probation: the child signals `MediaStation.ConfigBlocked.<pid>`, and the start counts as failed with reason `configErrors`.
  - `src/MediaStation.Core/Supervise/SupervisedChild.cs:25` (ConfigBlockedEventName) @ 6437203c
  - `src/MediaStation.Core/Supervise/SupervisorRun.cs:309,431` (RunAsync, WaitForChildAsync) @ 6437203c
  - `tests/MediaStation.Core.Tests/ShellBridgeTests.cs:96` (ShellBridgeTests) @ 6437203c
- `--check-config`: one `file: path: reason` line per error on stdout, exit 6, or `config ok: <dir>`, exit 0. `src/MediaStation.Core/Cli/ConfigCheck.cs:22` (Evaluate) @ 6437203c
- `--calibrate-input`: exit 6. `src/MediaStation.Core/Cli/StartDecision.cs:174` (CalibrationExit) @ 6437203c
- `--smoke`: failure `configInvalid`. `src/MediaStation.Core/Smoke/SmokeFlow.cs:281` (ConfigInvalid) @ 6437203c
- The supervisor does not restart after exit 6 or 10. `src/MediaStation.Core/Supervise/SupervisorBackoff.cs:28` (SupervisorBackoff) @ 6437203c
- A bad `install.json` gives exit 10. A missing one means the default data root `%LOCALAPPDATA%\MediaStation`. `src/MediaStation.Core/Install/DataRootResolution.cs:51-120` (Resolve, FromText) @ 6437203c

## 2. (where) `settings.json` and `input.json` keys

**`settings.json`.** Definitions are in `src/MediaStation.Core/Config/Settings.cs` (Settings, UpdateSettings) @ 6437203c. Rules are in `src/MediaStation.Core/Config/ConfigValidation.cs:583-638` (CheckSettings) @ 6437203c. The file is required, but `{}` is valid. Times are integers.

| Key | Def line | Type, default | Allowed | One use (all @ 6437203c) |
|---|---|---|---|---|
| `ratingPendingDays` | 11 | int, 7 (days) | >0 | **no consumer found**; only `ConfigValidation.cs:585` (CheckSettings) |
| `startingTimeout` | 14 | int, 30 s | 1–600 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:216` (Orchestrator) |
| `stoppingTimeout` | 17 | int, 45 s | 1–600 | same file `:217` |
| `cdpConnectTimeout` | 20 | int, 15 s | >0 and < `startingTimeout` | same file `:218` (adoption window) |
| `cdpReconnectTimeout` | 23 | int, 30 s | 1–600 | same file `:218` |
| `foregroundSettleMs` | 26 | int, 300 | 100–2000 | same file `:213` |
| `pauseConfirmMs` | 29 | int, 500 | 100–2000 | same file `:215` |
| `windowResultTimeout` | 32 | int, 5 s | 1–600 | same file `:214` |
| `moonlightExe` | 38 | string?, null (= `%ProgramFiles%\Moonlight Game Streaming`) | absent, or non-blank fully qualified path | `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:123` (pins App wiring) |
| `update.repo` | 47 | string, `fpiechowski/mediastation` | GitHub `owner/name` | same test file `:33` |
| `update.channel` | 50 (enum 54-58) | enum, `release` | `release`, `prerelease` | same test file `:35` |

**`input.json`.** Definitions are in `src/MediaStation.Core/Config/InputConfig.cs` (InputConfig, InputTiming, InputGamepad, InputDevice) @ 6437203c. Rules are in `src/MediaStation.Core/Config/ConfigValidation.cs:386-576` (CheckInput, CheckHid, CheckGamepad) @ 6437203c. Use sites are in `src/MediaStation.Core/Input/` @ 6437203c.

Action kinds are `up, down, left, right, ok, back, home, keyboard` (`src/MediaStation.Core/Contracts/Action.cs:4`, ActionKind). Sources are `remote, keyboard, gamepad` (same file `:25`).

| Key | Def line | Type, default | Allowed | One use |
|---|---|---|---|---|
| `devices` | 10 | array, required | may be empty | `InputPolicy.cs:154` |
| `devices[].signature` | 117 | string, required | non-blank, unique ignoring case; `*` only as the whole value and only with source `keyboard` | `InputPolicy.cs:171` |
| `devices[].source` | 117 | enum, required | a source value | `InputPolicy.cs:173` |
| `devices[].keys` | 117 | map, required | key `0xNN` in 0x01–0xFE, value an action kind; same VK has the same kind across devices | `InputPolicy.cs:161` |
| `devices[].hid` | 123 | map?, null | only `remote`; key `0x000C:0x<usage>`, not 0, 0x0223 or 0x0224; value only `keyboard`; one key per action | `InputPolicy.cs:175` |
| `gamepadHome` | 10 | array of buttons, required | at least 2 distinct, no repeats | `GamepadPolicy.cs:38` |
| `gamepad` | 13 | object, defaults | not null | `GamepadPolicy.cs:33-35` |
| `timing.longPressMs` | 23 | int, 600 | >0 | `InputPolicy.cs:150` |
| `timing.repeatDelayMs` | 26 | int, 400 | >0 and <60000 | `InputPolicy.cs:151` |
| `timing.repeatIntervalMs` | 29 | int, 120 | >0 and delay+interval <60000 (`InputPolicy.cs:105`) | `InputPolicy.cs:152` |

The `gamepad.*` keys are each an action kind or null (null disables). They are also the button names allowed in `gamepadHome` (`InputConfig.cs:39-78,133-149`). All reach `GamepadPolicy.cs:35` through `Mappings`.

| Key | Default |
|---|---|
| `dpadUp`, `dpadDown`, `dpadLeft`, `dpadRight` | `up`, `down`, `left`, `right` |
| `a` / `b` / `y` | `ok` / `back` / `keyboard` |
| `start`, `back`, `leftThumb`, `rightThumb`, `leftShoulder`, `rightShoulder`, `x` | null |

A button listed in `gamepadHome` must have no mapping (`ConfigValidation.cs:569`).

## 3. (how) Shell page, focus, bridge
**The page's own screen choice and focus movement are in `web/shell`, which I did not search.** This is the host side.

**Screen and state**
- `src/MediaStation.Core/Contracts/ShellSnapshot.cs:6,76-83` (ShellScreen, ShellSnapshot) @ 6437203c: screens are `placeholder` and `configError`. Fields are `rev, screen, configErrors, apps, focusRequest, shellOsk, update`.
- Same file `:33,46,65` (AppSnapshot, FocusRequest, UpdateSnapshot) @ 6437203c: per-app fields, `focusRequest{target,seq}`, and `update{available,version,phase}`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs:317-336` (Snapshot) @ 6437203c: builds the running snapshot.

**Focus and input**
- Default focus requests: `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:75,101` (OnDefaultFocus, OnSystemResumed) @ 6437203c.
- Focus on an app's tile: `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:113,203` (EnterNotRunning, EnterFailed) @ 6437203c.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:66-78` (OnAction, IsShellAction) @ 6437203c: in shell mode the page receives arrows (press, repeat), OK (press, long) and Back (press). A Home press is forwarded in every mode, except where an open keyboard handles it first.

**Message kinds on the bridge.** The envelope is `{v:1,type,payload}` (`src/MediaStation.Core/Contracts/Envelope.cs:6`, Envelope @ 6437203c).
- Page to host: `ready`, `launchApp`, `restartApp`, `closeApp` (each with `appId`) and `installUpdate` (`{}`).
  - `tests/MediaStation.Core.Tests/ShellMessageGateTests.cs:19,26-45` (ShellMessageGateTests) @ 6437203c
- Host to page: `snapshot` and `action`.
  - `tests/MediaStation.Core.Tests/ShellOutboxTests.cs:21,36,70,99` (ShellOutboxTests) @ 6437203c: snapshot goes first and latest wins. Actions before `ready` or older than 1 s are dropped.
- Other types, wrong version and foreign origin are rejected. `ShellMessageGateTests.cs:56-113` @ 6437203c
- Implementation is in `src/MediaStation.App/Shell/{ShellBridge,ShellMessageGate,ShellOutbox}.cs` (`MediaStation.Core.Tests.csproj:114-117`).

## 4. (how) Text input and on-screen keyboard

**Open**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:39-50` (OnAction) @ 6437203c: the Keyboard action, in app mode or shell mode.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:120,137` (OnKeyboardInApp, OpenOsk) @ 6437203c: target is Web (focused field), None, or Foreground window. On the home screen it is None, so no text goes anywhere.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs:51-59` (OnPageTextFocus) @ 6437203c: opens by itself when a web page reports text focus. A keyboard opened without a field gains one.

**Drive**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:175-193` (OnOskAction) @ 6437203c: Actions go to the panel as `SendOskAction`.
- `src/MediaStation.Core/Ports/Ports.cs:154` (IOskPort) @ 6437203c: the commands carry no text.
- Panel logic: `tests/MediaStation.Core.Tests/OskPanelTests.cs:750` (OskPanelController) @ 6437203c.

**Close**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Osk.cs:177-187,201,256` (OnOskAction, OnOskCloseRequested, CloseOskAfterExit) @ 6437203c: Home, Keyboard, panel Back or Done, lost target, app leaving.
- `src/MediaStation.Core/Orchestrator/Orchestrator.TextFocus.cs:63-66` @ 6437203c: lost text focus.

**Who receives the text**
- `tests/MediaStation.Core.Tests/OskWindowSourceTests.cs:534-577` (OskWindowSourceTests) @ 6437203c: only `src/MediaStation.App/Platform/Window/WindowOskPort.cs` calls the sinks.
- Web: `src/MediaStation.Core/Ports/Ports.cs:74` (IWebTextSink) @ 6437203c, CDP `Input.insertText`, Backspace by key events. Tests: `tests/MediaStation.Core.Tests/BrowserHostTests.Osk.cs:14,92,206` @ 6437203c.
- Other windows: `src/MediaStation.Core/Ports/Ports.cs:94` (IForegroundTextSink) @ 6437203c, `SendInput`, only while that window is foreground. Tests: `tests/MediaStation.Core.Tests/ForegroundTextSinkTests.cs:145-270` @ 6437203c.

## 5. (how) Updates
The App `Updater` (fetch, download, unpack) is outside my area.

**Gate and timing**
- `src/MediaStation.Core/Update/UpdateGate.cs:18` (Reason) @ 6437203c: no checks when not installed, on a dev server, or with an invalid current version.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs:11,34,52` (UpdateCheckPolicy, AddUpdateStart, OnUpdateCheckTimer) @ 6437203c: check at start, then every 24 h.

**Choosing a release**
- `src/MediaStation.Core/Update/UpdateEndpoint.cs:32-66` (Resolve) @ 6437203c: `releases/latest` and `releases?per_page=30`. The `MEDIASTATION_UPDATE_API` override accepts loopback http only.
- `src/MediaStation.Core/Update/GitHubRelease.cs:20,61` (Parse, ParseList) @ 6437203c
- `src/MediaStation.Core/Update/UpdateOffer.cs:32-81` (Decide) @ 6437203c: rejects a draft, a prerelease on the release channel, a tag that is not `v<version>`, a version not newer or already rejected, missing `MediaStation-<v>-win-x64.zip` or `.sha256`, and a foreign asset URL.
- Same file `:89-121` (Choose) @ 6437203c: highest acceptable version from a list.
- `src/MediaStation.Core/Update/Sha256File.cs:19` (Parse) @ 6437203c

**Applying**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Update.cs:72,87,107,123` (OnUpdateAvailable to OnUpdateCommandFailed) @ 6437203c: available, then `installUpdate`, `DownloadUpdate`, staged, `ApplyUpdate`, or Failed.
- `src/MediaStation.Core/Ports/Ports.cs:244,253` (IUpdatePort, IUpdaterPort) @ 6437203c
- `src/MediaStation.Core/Supervise/HandoffRequest.cs:23` (HandoffRequest) @ 6437203c: the child leaves a handoff file and exits 15.
- `src/MediaStation.Core/Supervise/SupervisorRun.cs:890` (TryHandoffAsync) @ 6437203c, with `src/MediaStation.Core/Supervise/SupervisorHandoff.cs:35-77` (Plan, Build): repoint the task and start the new supervisor with `--rollback-to`.
- `src/MediaStation.Core/Supervise/RollbackPolicy.cs:28,42` (RollbackPolicy) @ 6437203c: rollback after 3 failed starts; readiness limit 120 s.
- `src/MediaStation.Core/Supervise/ApplyVersionTarget.cs:34` (Resolve) @ 6437203c: checks a `--apply-version` target.

**Channel path**
- `settings.json` `update.channel` → `Settings.cs:50` → `new Updater(..., channel: config.Settings.Update.Channel)`, pinned at `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:35` @ 6437203c → `UpdateOffer.Decide` parameter or `Choose`. The Updater's choice between those two is outside my area.

## 6. (how) Install, repair, remove, release
`tools/install.ps1` and `release.yml` are outside my area. Everything here is what the tests assert.

**Install** (`tests/MediaStation.Core.Tests/InstallScriptTests.cs` (InstallScriptTests) @ 6437203c)
- `:36,60`: parameters `-Package, -InstallRoot, -DataRoot, -TaskName`.
- `:443-497`: what a good install leaves:
  - version folder `<InstallRoot>\<version>` with the exe;
  - `install.json` without BOM: `schemaVersion` 1, `taskName`, and `dataRoot` only when given;
  - `config, data, profiles, logs` in the data root;
  - no `.partial` folder or `install.json.tmp` left.
- `:525-573` (AssertStubs): scheduled task for the current user.
  - Runs `MediaStation.exe --supervise` in the version folder, at logon.
  - Interactive with `RunLevel Limited`; no time limit, priority 4, `IgnoreNew`, runs on battery, `-Force`.
- `:32`: step 5 exceptions become exit code 1. This is a comment in the test, and the other steps are not numbered there.
- I found no assertion about elevation beyond `Limited`.

**Repair**
- `:81-133`: a second run of the same version says "already installed", keeps the exe, re-registers the task and rewrites a bad `install.json`.

**Remove**
- Nothing found. `git grep -i uninstall` in both paths at 6437203c gave only the guard case that forbids `Unregister-ScheduledTask` (`InstallScriptTests.cs:139-143`).

**Release** (`tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs` (ReleaseWorkflowTests) @ 6437203c)
- `:89-136`: trigger is `v*` tags only, one Windows job, `contents: write`, four first-party actions.
- `:791-865` (OrderProblems), in order:
  1. checkout and version;
  2. tag is on master or a release branch;
  3. .NET and Node setup;
  4. gate (`:18`, `run-gates.ps1 -Ref release`), with logs uploaded on failure;
  5. `tools/package.ps1`;
  6. `tools/check-release-package.ps1`, self-test then `-Zip -Manual`;
  7. publish.
- `:154-166,1049`: publishes the zip and `.sha256` with `gh release create --verify-tag`; `--prerelease` when the version has `-`; never overwrites.
- `:1063-1135`: `package.ps1` checks the exe version and `page\runtime.js`, restores projects before publish, and finalizes the `.sha256` last.

## 7. (how) `moonlight` entries
Implementation is `src/MediaStation.App/Hosts/Moonlight/{MoonlightHost,MoonlightCli}.cs` (`MediaStation.Core.Tests.csproj:107-108`). Below, `CliTests` is `tests/MediaStation.Core.Tests/MoonlightCliTests.cs` and `HostTests` is `tests/MediaStation.Core.Tests/MoonlightHostTests.cs`, both @ 6437203c.

**Start**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs:59` (OnLaunchApp) @ 6437203c: `StartApp`.
- `CliTests:13-16`: `stream <host> <app> --display-mode borderless --mute-on-focus-loss`.
- `CliTests:203`, `HostTests:100`: app mode (no `host` or `app`) passes no arguments.
- `CliTests:21-39`: exe is `moonlightExe` or the default; no fallback if the configured file is missing.
- `CliTests:184`, `HostTests:613`: working directory set, MediaStation environment variables removed.
- `CliTests:161`, `HostTests:636`: waits for the SDL stream window and skips the Qt connecting window.
- `CliTests:478`, `HostTests:885`: window wait is 1–20 s, derived from `startingTimeout`; on timeout the tree is killed.

**Adopt**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:27` (OnOrchestratorStarted) @ 6437203c: `ProbeExisting`.
- `CliTests:48-63,93-153,317`: matches image path and command-line tokens; app mode matches a client with no arguments.
- `HostTests:515,1912,2125`: adopts a live client and starts no second one.

**Foreground**
- `HostTests:1884`: the host never raises a window itself.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Attach.cs:85` (OnAppWindowAttached) @ 6437203c: `ActivateWindow`.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs:79` (OnResume) @ 6437203c: `ActivateWindow` on return.
- `src/MediaStation.Core/Orchestrator/Orchestrator.Leave.cs:43` (HideCommands) @ 6437203c: mutes the process tree on leave.

**Stop**
- `src/MediaStation.Core/Orchestrator/Orchestrator.Stop.cs:60` (OnStop) @ 6437203c: `StopApp`.
- `CliTests:240`, `HostTests:1072`: `quit <host>`.
- `HostTests:1131,1162`: `WM_CLOSE` after 30 s, kill at 35 s.
- `HostTests:120`: app mode closes the window, no `quit`.

**Read back**
- `CliTests:337-465`: client log files (timeout hints; a quit answer with status 200).
- Process list, command lines and exit code. `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:76` (OnProcessExited) @ 6437203c treats app-mode exit 0 as a normal close.

**Back**
- `src/MediaStation.Core/Config/AppsConfig.cs:85` (MoonlightApp) @ 6437203c: default `key:Escape`.

## 8. (what touches) Writers under the data root, logs excluded
Core itself writes nothing: `src/MediaStation.Core/BannedSymbols.txt:6` @ 6437203c bans file I/O.

| File | Trigger | Partial-write protection | Citation (@ 6437203c) |
|---|---|---|---|
| `config\input.json` | `--calibrate-input --pick-keyboard` | atomic replace, keeps the previous copy | `src/MediaStation.Core/Input/KeyboardPick.cs:32,52` (Finish); `src/MediaStation.Core/Ports/Ports.cs:210-219` (IInputConfigFile) |
| `probation.json` | supervisor probation state (write, delete) | contract says atomic; adapter in App | `src/MediaStation.Core/Supervise/SupervisorRun.cs:137-149,594` (IProbationFile, WriteProbation) |
| `rejected-versions.json` | rollback adds; readiness clears | contract says atomic; adapter in App | `SupervisorRun.cs:108,758,873` (IRejectedVersionsFile, ClearRejected, Reject) |
| `audio-muted.json` | muted process set changes, cleanup | temp file then replace | `tests/MediaStation.Core.Tests/AudioMuteJournalTests.cs:145,290-322` (AudioMuteJournalTests) |
| `staging\handoff-<pid>.json` | child before exit 15; supervisor deletes on read | none stated in area | `src/MediaStation.Core/Supervise/HandoffRequest.cs:27` (FileName); `SupervisorRun.cs:58` (IHandoffPort) |
| `staging\apply-version.request.json` | `--apply-version <path>` | none stated in area | `src/MediaStation.Core/Supervise/ApplyVersionRequest.cs:15` (ApplyVersionRequest) |
| `staging\` download and unpack | update download | writer is in App, not searched | `tests/MediaStation.Core.Tests/CompositionRootStartupOrderTests.cs:35` (Paths.Staging) |
| `profiles\<appId>\` | written by Edge through `--user-data-dir` | n/a | `tests/MediaStation.Core.Tests/BrowserHostTests.Launch.cs:14-18` |

This list may miss App writers that no test in the area shows.

## 9. (how) Tests and commands

**Config validation** (all @ 6437203c, under `tests/MediaStation.Core.Tests/`)
- `ConfigValidationTests.cs:75,209,307,370,1742` (samples in `tools/samples/config`)
- `ConfigPreflightTests.cs:18` (ConfigPreflightTests)
- `ConfigFileStateTests.cs:10` (ConfigFileStateTests)
- `CheckConfigModeTests.cs:47` (CheckConfigModeTests)

**Shell focus movement**
- No test of it in my area. I searched `web/shell|"web", "shell"|focusMove|moveFocus|spatial|vitest run` (excluding `ConfigurationPlaceGuardTests.cs`) at 6437203c. The only relevant hit is `OskWindowSourceTests.cs:330`, which reads `stage.ts` for keyboard geometry.

**Host–page contracts** (same folder, @ 6437203c)
- `CoreMessageContractTests.cs:13` (CoreMessageContractTests)
- `ShellSnapshotContractTests.cs:33` (ShellSnapshotContractTests)
- `ShellMessageGateTests.cs:6` and `ShellBridgeTests.cs:12`
- `SchemaExportTests.cs:16,55` (schemas to `web/contracts/schema`, literals to `web/contracts/host/host-literals.json`)
- `BrowserHostTests.TransportLiterals.cs:85` (CDP page transport)

**Commands**
- `dotnet test MediaStation.slnx --filter "Category!=Desktop"`: `tests/MediaStation.Core.Tests/ReleaseWorkflowTests.cs:783` (GateProblems) @ 6437203c.
- `dotnet test --filter Category=SchemaExport` or `npm run contracts:export`: `tests/MediaStation.Core.Tests/SchemaExportTests.cs:10` @ 6437203c.
- `tools/run-gates.ps1` (`-Ref ci` or `release`): `tests/MediaStation.Core.Tests/CiWorkflowTests.cs:13` @ 6437203c. Its steps are at `tests/MediaStation.Core.Tests/RunGatesScriptTests.cs:12,28` @ 6437203c: `dotnet-test, dotnet-list-desktop, npm-ci, npm-contracts, npm-build-shell, npm-typecheck, npm-test, npm-test-edge, selftests, coverage-map`.
- `npm run test:edge`, run in `web/`: `RunGatesScriptTests.cs:48-51` @ 6437203c.
